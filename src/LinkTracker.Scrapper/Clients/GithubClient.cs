using System.Net;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class GithubClient(HttpClient httpClient) : IGithubClient
{
    public async Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default)
    {
        var url = $"/repos/{owner}/{repo}";

        var response = await httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<GithubRepositoryResponse>(cancellationToken);
    }
}