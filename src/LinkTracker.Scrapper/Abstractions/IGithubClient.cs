using LinkTracker.Scrapper.DTO;

namespace LinkTracker.Scrapper.Abstractions;

public interface IGithubClient
{
    Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default);
}