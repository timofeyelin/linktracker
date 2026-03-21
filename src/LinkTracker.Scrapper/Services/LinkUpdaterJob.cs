using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTOs;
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
                var representativeLink = group.First();

                var chatIds = group.Select(x => x.TgChatId).Distinct().ToArray();

                try
                {
                    var uri = new Uri(representativeLink.Url);

                    var (hasUpdate, description, newDate) = uri.Host switch
                    {
                        "github.com" => await CheckGithubUpdateAsync(representativeLink, ct),
                        "stackoverflow.com" => await CheckStackOverflowUpdateAsync(representativeLink, ct),
                        _ => (false, null, null)
                    };

                    if (hasUpdate && description != null && newDate != null)
                    {
                        await botClient.SendUpdateAsync(new LinkUpdate { Id = representativeLink.Id, Url = representativeLink.Url, Description = description, TgChatIds = chatIds }, ct);

                        foreach (var trackedLink in group)
                        {
                            await linkService.UpdateLinkLastUpdatedAsync(trackedLink.Id, newDate.Value, ct);
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Ошибка при проверке ссылки {Url}", representativeLink.Url);
                }
            }

            offset += limit;
        }
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckGithubUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var uri = new Uri(link.Url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2)
        {
            return (false, null, null);
        }

        var owner = segments[0];
        var repo = segments[1];

        var response = await githubClient.GetRepositoryAsync(owner, repo, ct);
        if (response == null)
        {
            return (false, null, null);
        }

        if (response.UpdatedAt > link.LastUpdatedAt)
        {
            logger.LogInformation("Найдено обновление в GitHub: {Url}", link.Url);
            var desc = $"Появилось обновление в репозитории {response.FullName}!\nВремя обновления: {response.UpdatedAt:f}";

            return (true, desc, response.UpdatedAt);
        }

        return (false, null, null);
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckStackOverflowUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var uri = new Uri(link.Url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');

        if (segments.Length < 2 ||
            !segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) ||
            !long.TryParse(segments[1], out var questionId))
        {
            return (false, null, null);
        }

        var response = await stackOverflowClient.GetQuestionAsync(questionId, ct);
        var question = response?.Items.FirstOrDefault();
        if (question == null)
        {
            return (false, null, null);
        }

        var lastActivityDate = DateTimeOffset.FromUnixTimeSeconds(question.LastActivityDate);

        if (lastActivityDate > link.LastUpdatedAt)
        {
            logger.LogInformation("Найдено обновление на StackOverflow: {Url}", link.Url);
            var desc = $"Обновление в вопросе: {question.Title}!";

            return (true, desc, lastActivityDate);
        }

        return (false, null, null);
    }
}