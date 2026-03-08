using System.Net;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class GithubClient : IGithubClient
{
    private readonly HttpClient _httpClient;

    public GithubClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default)
    {
        var url = $"/repos/{owner}/{repo}";

        var response = await _httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<GithubRepositoryResponse>(cancellationToken);
    }
}