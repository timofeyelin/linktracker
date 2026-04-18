using System.Collections.Concurrent;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;
using Quartz;

namespace LinkTracker.Scrapper.Services;

[DisallowConcurrentExecution]
public class LinkUpdaterJob(ILogger<LinkUpdaterJob> logger, IServiceScopeFactory scopeFactory, IOptions<SchedulerOptions> schedulerOptions) : IJob
{
    private readonly int _batchSize = schedulerOptions.Value.BatchSize;
    private readonly TimeSpan _expirationTime = schedulerOptions.Value.ExpirationTime;
    private readonly int _threads = schedulerOptions.Value.ParallelThreads;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        using var mainScope = scopeFactory.CreateScope();
        var mainLinkService = mainScope.ServiceProvider.GetRequiredService<ILinkService>();
        var mainMessageSender = mainScope.ServiceProvider.GetRequiredService<IMessageSender>();

        var links = await mainLinkService.GetLinksForUpdateAsync(_batchSize, _expirationTime, ct);
        if (links.Count == 0)
        {
            return;
        }

        var failedLinks = new ConcurrentBag<(string Url, long[] ChatIds)>();
        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = _threads, CancellationToken = ct };

        await Parallel.ForEachAsync(
            links,
            parallelOptions,
            async (link, token) =>
            {
                var allChatIds = link.Subscriptions.Select(x => x.ChatId).Distinct().ToArray();

                using var threadScope = scopeFactory.CreateScope();
                var linkService = threadScope.ServiceProvider.GetRequiredService<ILinkService>();
                var messageSender = threadScope.ServiceProvider.GetRequiredService<IMessageSender>();
                var handlers = threadScope.ServiceProvider.GetServices<ILinkUpdateSourceHandler>();

                try
                {
                    if (!Uri.TryCreate(link.Url, UriKind.Absolute, out var uri))
                    {
                        logger.LogWarning("Невалидный URL: {Url}", link.Url);
                        return;
                    }

                    var trackedLink = new TrackedLink { Id = link.Id, Url = link.Url, LastUpdatedAt = link.LastUpdatedAt };

                    var handler = handlers.FirstOrDefault(x => x.CanHandle(uri));
                    var updates = handler is null ? Array.Empty<LinkUpdate>() : await handler.GetUpdatesAsync(trackedLink, token);

                    foreach (var update in updates)
                    {
                        var filteredChatIds = link.Subscriptions.Where(sub => sub.Filters.Count == 0 || sub.Filters.Any(f => update.Description.Contains(f, StringComparison.OrdinalIgnoreCase))).Select(sub => sub.ChatId).Distinct().ToArray();

                        if (filteredChatIds.Length > 0)
                        {
                            await messageSender.SendAsync(update with { ChatIds = filteredChatIds }, token);
                        }
                    }

                    if (updates.Length > 0)
                    {
                        await linkService.UpdateLinkLastUpdatedAsync(link.Id, DateTimeOffset.UtcNow, token);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Ошибка при обработке {Url}", link.Url);
                    failedLinks.Add((link.Url, allChatIds));
                }
            }
        );

        if (!failedLinks.IsEmpty)
        {
            await SendErrorReportAsync(failedLinks, mainMessageSender, ct);
        }
    }

    private async Task SendErrorReportAsync(IEnumerable<(string Url, long[] ChatIds)> failedLinks, IMessageSender messageSender, CancellationToken ct)
    {
        var reportsByChat = failedLinks.SelectMany(f => f.ChatIds.Select(chatId => new { chatId, f.Url })).GroupBy(x => x.chatId);

        foreach (var chatGroup in reportsByChat)
        {
            var message = "Не удалось проверить некоторые ссылки из-за временных проблем:\n" + string.Join("\n", chatGroup.Select(x => $"• {x.Url}"));

            await messageSender.SendAsync(
                new LinkUpdate { ChatIds = [chatGroup.Key], Description = message, Url = "System Report" },
                ct
            );
        }
    }
}