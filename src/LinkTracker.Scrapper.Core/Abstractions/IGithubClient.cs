using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IGithubClient
{
    Task<GithubRepositoryResponse?> GetRepositoryAsync(string url, CancellationToken cancellationToken = default);
}