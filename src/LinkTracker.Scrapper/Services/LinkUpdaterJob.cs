using System.Collections.Concurrent;
using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Enums;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;
using Quartz;

namespace LinkTracker.Scrapper.Services;

[DisallowConcurrentExecution]
public class LinkUpdaterJob(ILogger<LinkUpdaterJob> logger, IServiceScopeFactory scopeFactory, IOptions<SchedulerOptions> schedulerOptions, IOptions<ScrapperOptions> scrapperOptions) : IJob
{
    private readonly int _batchSize = schedulerOptions.Value.BatchSize;
    private readonly TimeSpan _expirationTime = schedulerOptions.Value.ExpirationTime;
    private readonly int _threads = schedulerOptions.Value.ParallelThreads;
    private readonly bool _useOutbox = scrapperOptions.Value.NotificationType != NotificationTransport.HTTP;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        using var mainScope = scopeFactory.CreateScope();
        var mainLinkService = mainScope.ServiceProvider.GetRequiredService<ILinkService>();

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
                var unitOfWork = threadScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var handlers = threadScope.ServiceProvider.GetServices<ILinkUpdateSourceHandler>();

                try
                {
                    if (!Uri.TryCreate(link.Url, UriKind.Absolute, out var uri))
                    {
                        logger.LogWarning("Некорректный URL: {Url}", link.Url);
                        await unitOfWork.BeginAsync(token);
                        await unitOfWork.Links.UpdateLinkCheckedAtAsync(link.Id, DateTimeOffset.UtcNow, token);
                        await unitOfWork.CommitAsync(token);
                        return;
                    }

                    var trackedLink = new TrackedLink
                    {
                        Id = link.Id,
                        Url = link.Url,
                        LastUpdatedAt = link.LastUpdatedAt,
                        LastCheckedAt = link.LastCheckedAt,
                    };
                    var handler = handlers.FirstOrDefault(x => x.CanHandle(uri));
                    var updates = handler is null ? Array.Empty<LinkUpdate>() : await handler.GetUpdatesAsync(trackedLink, token);
                    var directNotifications = new List<(LinkUpdate Update, Guid EventId)>();

                    await unitOfWork.BeginAsync(token);

                    if (updates.Length > 0)
                    {
                        foreach (var update in updates)
                        {
                            var filteredChatIds = link.Subscriptions.Where(sub => sub.Filters.Count == 0 || sub.Filters.Any(f => update.Description.Contains(f, StringComparison.OrdinalIgnoreCase))).Select(sub => sub.ChatId).Distinct().ToArray();

                            if (filteredChatIds.Length == 0)
                            {
                                continue;
                            }

                            var eventId = Guid.NewGuid();
                            var notification = update with { ChatIds = filteredChatIds, EventId = eventId };

                            if (_useOutbox)
                            {
                                var payload = JsonSerializer.Serialize(notification);
                                var outboxMessage = new OutboxMessage
                                {
                                    Id = eventId,
                                    EventType = OutboxEventType.LinkUpdate,
                                    Payload = payload,
                                    CreatedAt = DateTimeOffset.UtcNow,
                                };

                                await unitOfWork.Outboxes.AddAsync(outboxMessage, token);
                            }
                            else
                            {
                                directNotifications.Add((notification, eventId));
                            }
                        }

                        await unitOfWork.Links.UpdateLinkLastUpdatedAsync(link.Id, DateTimeOffset.UtcNow, token);
                    }
                    else
                    {
                        await unitOfWork.Links.UpdateLinkCheckedAtAsync(link.Id, DateTimeOffset.UtcNow, token);
                    }

                    await unitOfWork.CommitAsync(token);

                    if (!_useOutbox)
                    {
                        var messageSender = threadScope.ServiceProvider.GetRequiredService<IMessageSender>();
                        foreach (var (notification, eventId) in directNotifications)
                        {
                            await messageSender.SendAsync(notification, eventId, token);
                        }
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Ошибка при обработке ссылки {Url}", link.Url);
                    failedLinks.Add((link.Url, allChatIds));
                }
            }
        );

        if (!failedLinks.IsEmpty)
        {
            await SaveErrorReportAsync(failedLinks, ct);
        }
    }

    private async Task SaveErrorReportAsync(IEnumerable<(string Url, long[] ChatIds)> failedLinks, CancellationToken cancellationToken)
    {
        var reportsByChat = failedLinks.SelectMany(f => f.ChatIds.Select(chatId => new { chatId, f.Url })).GroupBy(x => x.chatId);
        using var scope = scopeFactory.CreateScope();

        if (!_useOutbox)
        {
            var messageSender = scope.ServiceProvider.GetRequiredService<IMessageSender>();
            foreach (var chatGroup in reportsByChat)
            {
                var eventId = Guid.NewGuid();
                var update = new LinkUpdate
                {
                    ChatIds = [chatGroup.Key],
                    Description = CreateErrorReportText(chatGroup.Select(x => x.Url)),
                    Url = "link-tracker://system-report",
                    Author = LinkUpdate.SystemAuthor,
                    EventId = eventId,
                };

                await messageSender.SendAsync(update, eventId, cancellationToken);
            }

            return;
        }

        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync(cancellationToken);

        foreach (var chatGroup in reportsByChat)
        {
            var eventId = Guid.NewGuid();
            var update = new LinkUpdate
            {
                ChatIds = [chatGroup.Key],
                Description = CreateErrorReportText(chatGroup.Select(x => x.Url)),
                Url = "link-tracker://system-report",
                Author = LinkUpdate.SystemAuthor,
                EventId = eventId,
            };
            var payload = JsonSerializer.Serialize(update);
            var outboxMessage = new OutboxMessage
            {
                Id = eventId,
                EventType = OutboxEventType.LinkUpdate,
                Payload = payload,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            await unitOfWork.Outboxes.AddAsync(outboxMessage, cancellationToken);
        }

        await unitOfWork.CommitAsync(cancellationToken);
    }

    private static string CreateErrorReportText(IEnumerable<string> urls)
    {
        return "Некоторые ссылки не удалось проверить из-за временных проблем:\n" + string.Join("\n", urls.Select(url => $"- {url}"));
    }
}
