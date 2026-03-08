using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Abstractions;

public interface IGithubClient
{
    Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default);
}