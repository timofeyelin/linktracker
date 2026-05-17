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
        var threshold = link.LastCheckedAt ?? link.LastUpdatedAt;
        var issues = await githubClient.GetIssuesAsync(link.Url, threshold, cancellationToken);

        if (issues.Count == 0)
        {
            return [];
        }

        var updates = new List<LinkUpdate>();

        foreach (var issue in issues)
        {
            var isPullRequest = issue.PullRequest != null;
            var eventType = isPullRequest ? "Pull Request" : "Issue";

            if (issue.CreatedAt <= threshold)
            {
                continue;
            }

            var repositoryName = GetRepositoryName(link.Url);
            var body = TextFormatter.Normalize(issue.Body);
            var createdAt = TextFormatter.FormatTimestamp(issue.CreatedAt);
            var description = $"{eventType} в {repositoryName} от {issue.User.Login}: {issue.Title}\n" + $"Дата: {createdAt}\n" + $"Текст: {body}";

            logger.LogDebug("Новый {Type} в GitHub: {Title} от {Author}", eventType, issue.Title, issue.User.Login);

            updates.Add(
                new LinkUpdate
                {
                    Id = link.Id,
                    Url = link.Url,
                    Description = description,
                    Author = issue.User.Login,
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

    private static string GetRepositoryName(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2 ? $"{segments[0]}/{segments[1]}" : url;
    }
}
