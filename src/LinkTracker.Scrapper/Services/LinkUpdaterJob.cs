using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.Domain;
using LinkTracker.Scrapper.DTOs;
using Quartz;

namespace LinkTracker.Scrapper.Services;

[DisallowConcurrentExecution]
public class LinkUpdaterJob : IJob
{
    private readonly IBotClient _botClient;
    private readonly IGithubClient _githubClient;
    private readonly ILinkService _linkService;
    private readonly ILogger<LinkUpdaterJob> _logger;
    private readonly IStackOverflowClient _stackOverflowClient;
    
    public LinkUpdaterJob(
        ILogger<LinkUpdaterJob> logger,
        ILinkService linkService,
        IGithubClient githubClient,
        IStackOverflowClient stackOverflowClient,
        IBotClient botClient)
    {
        _logger = logger;
        _linkService = linkService;
        _githubClient = githubClient;
        _stackOverflowClient = stackOverflowClient;
        _botClient = botClient;
    }

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        
        var allLinks = await _linkService.GetAllLinksAsync(ct);
        
        var groupedLinks = allLinks.GroupBy(link => link.Url).ToList();

        foreach (var group in groupedLinks)
        {
            var representativeLink = group.First();
            
            var chatIds = group.Select(x => x.TgChatId).Distinct().ToArray();

            try
            {
                var uri = new Uri(representativeLink.Url);
                
                (bool hasUpdate, string? description, DateTimeOffset? newDate) = uri.Host switch
                {
                    "github.com" => await CheckGithubUpdateAsync(representativeLink, ct),
                    "stackoverflow.com" => await CheckStackOverflowUpdateAsync(representativeLink, ct),
                    _ => (false, null, null)
                };

                if (hasUpdate && description != null && newDate != null)
                {
                    await _botClient.SendUpdateAsync(new LinkUpdate
                    {
                        Id = representativeLink.Id,
                        Url = representativeLink.Url,
                        Description = description,
                        TgChatIds = chatIds
                    }, ct);
                    
                    foreach (var trackedLink in group)
                    {
                        await _linkService.UpdateLinkLastUpdatedAsync(trackedLink.Id, newDate.Value, ct);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при проверке ссылки {Url}", representativeLink.Url);
            }
        }
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckGithubUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var uri = new Uri(link.Url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2) return (false, null, null);

        var owner = segments[0];
        var repo = segments[1];

        var response = await _githubClient.GetRepositoryAsync(owner, repo, ct);
        if (response == null) return (false, null, null);

        if (response.UpdatedAt > link.LastUpdatedAt)
        {
            _logger.LogInformation("Найдено обновление в GitHub: {Url}", link.Url);
            var desc = $"Появилось обновление в репозитории {response.FullName}!\nВремя обновления: {response.UpdatedAt:f}";
            
            return (true, desc, response.UpdatedAt);
        }

        return (false, null, null);
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckStackOverflowUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        var uri = new Uri(link.Url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2 || !long.TryParse(segments[1], out var questionId))
        {
            return (false, null, null);
        }

        var response = await _stackOverflowClient.GetQuestionAsync(questionId, ct);
        var question = response?.Items.FirstOrDefault();
        if (question == null)
        {
            return (false, null, null);
        }

        var lastActivityDate = DateTimeOffset.FromUnixTimeSeconds(question.LastActivityDate);

        if (lastActivityDate > link.LastUpdatedAt)
        {
            _logger.LogInformation("Найдено обновление на StackOverflow: {Url}", link.Url);
            var desc = $"Обновление в вопросе: {question.Title}!";
            
            return (true, desc, lastActivityDate);
        }

        return (false, null, null);
    }
}