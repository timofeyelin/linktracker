using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using Quartz;

namespace LinkTracker.Scrapper.Services;

[DisallowConcurrentExecution]
public class LinkUpdaterJob(
    ILogger<LinkUpdaterJob> logger,
    ILinkService linkService,
    IGithubClient githubClient,
    IStackOverflowClient stackOverflowClient,
    IBotClient botClient)
    : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var limit = 50;
        var offset = 0;

        while (!ct.IsCancellationRequested)
        {
            var allLinks = await linkService.GetAllLinksAsync(limit, offset, ct);

            if (allLinks.Count == 0)
            {
                break;
            }

            var groupedLinks = allLinks.GroupBy(link => link.Url).ToList();

            foreach (var group in groupedLinks)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                var representativeLink = group.First();
                var chatIds = group.Select(x => x.ChatId).Distinct().ToArray();

                try
                {
                    if (!Uri.TryCreate(representativeLink.Url, UriKind.Absolute, out var uri))
                    {
                        continue;
                    }

                    var host = uri.Host.ToLowerInvariant().Replace("www.", "");

                    var (hasUpdate, description, newDate) = host switch
                    {
                        "github.com" => await CheckGithubUpdateAsync(representativeLink, ct),
                        "stackoverflow.com" => await CheckStackOverflowUpdateAsync(representativeLink, ct),
                        _ => (false, null, null)
                    };

                    if (hasUpdate && description != null && newDate != null)
                    {
                        await botClient.SendUpdateAsync(
                            new LinkUpdate { Id = representativeLink.Id, Url = representativeLink.Url, Description = description, ChatIds = chatIds },
                            ct
                        );

                        foreach (var trackedLink in group)
                        {
                            await linkService.UpdateLinkLastUpdatedAsync(trackedLink.Id, newDate.Value, ct);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (HttpRequestException ex)
                {
                    logger.LogWarning("Сетевая ошибка при проверке {Url}: {Message}", representativeLink.Url, ex.Message);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Критический сбой при обработке ссылки {Url}", representativeLink.Url);
                }
            }

            offset += limit;
        }
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckGithubUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var response = await githubClient.GetRepositoryAsync(link.Url, ct);

        if (response == null || response.UpdatedAt <= link.LastUpdatedAt)
        {
            return (false, null, null);
        }

        logger.LogInformation("Найдено обновление в GitHub: {Url}", link.Url);
        var desc = $"Появилось обновление в репозитории {response.FullName}!\nВремя обновления: {response.UpdatedAt:f}";
        return (true, desc, response.UpdatedAt);
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckStackOverflowUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var response = await stackOverflowClient.GetQuestionAsync(link.Url, ct);
        var question = response?.Items.FirstOrDefault();

        if (question == null)
        {
            return (false, null, null);
        }

        var lastActivityDate = DateTimeOffset.FromUnixTimeSeconds(question.LastActivityDate);
        if (lastActivityDate <= link.LastUpdatedAt)
        {
            return (false, null, null);
        }

        logger.LogInformation("Найдено обновление на StackOverflow: {Url}", link.Url);
        var desc = $"Обновление в вопросе: {question.Title}!";
        return (true, desc, lastActivityDate);
    }
}