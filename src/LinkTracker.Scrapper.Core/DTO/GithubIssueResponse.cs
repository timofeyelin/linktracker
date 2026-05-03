namespace LinkTracker.Scrapper.Core.DTO;

public record GithubIssueResponse
{
    public required string Title { get; init; }
    public required GithubUser User { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? Body { get; init; }
    public required string HtmlUrl { get; init; }
    public object? PullRequest { get; init; }
}
