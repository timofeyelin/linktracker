using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Utilities;

namespace LinkTracker.Scrapper.Services;

public class GithubLinkUpdateSourceHandler(IGithubClient githubClient, ILogger<GithubLinkUpdateSourceHandler> logger) : ILinkUpdateSourceHandler
{
    public bool CanHandle(Uri uri)
    {
        return NormalizeHost(uri.Host) == "github.com";
    }

    public async Task<LinkUpdate[]> GetUpdatesAsync(TrackedLink link, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос событий из GitHub API для репозитория: {Url}", link.Url);
        var issues = await githubClient.GetIssuesAsync(link.Url, link.LastCheckedAt, cancellationToken);

        if (issues.Count == 0)
        {
            return [];
        }

        var updates = new List<LinkUpdate>();

        foreach (var issue in issues)
        {
            var isPullRequest = issue.PullRequest != null;
            var eventType = isPullRequest ? "Pull Request" : "Issue";

            var threshold = link.LastCheckedAt ?? link.LastUpdatedAt;
            if (issue.CreatedAt <= threshold)
            {
                continue;
            }

            var preview = TextFormatter.Truncate(issue.Body);
            var description = $"{eventType} от {issue.User.Login}: {issue.Title}\n" + $"Дата: {issue.CreatedAt:f}\n" + $"Превью: {preview}";

            logger.LogDebug("Новый {Type} в GitHub: {Title} от {Author}", eventType, issue.Title, issue.User.Login);

            updates.Add(
                new LinkUpdate
                {
                    Id = link.Id,
                    Url = link.Url,
                    Description = description,
                }
            );
        }

        logger.LogInformation("Обнаружено {Count} новых событий GitHub для {Url}", updates.Count, link.Url);
        return updates.ToArray();
    }

    private static string NormalizeHost(string host)
    {
        return host.ToLowerInvariant().Replace("www.", "");
    }
}
