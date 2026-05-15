namespace LinkTracker.Scrapper.Core.DTO;

public record GithubUser
{
    public required string Login { get; init; }
}
