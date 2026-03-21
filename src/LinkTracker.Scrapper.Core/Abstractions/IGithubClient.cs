using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IGithubClient
{
    Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default);
}