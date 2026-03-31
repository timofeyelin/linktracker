using System.Net;
using System.Text.Json;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.DTO;

namespace LinkTracker.Scrapper.Clients;

public class GithubClient(HttpClient httpClient) : IGithubClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<GithubRepositoryResponse?> GetRepositoryAsync(string owner, string repo, CancellationToken cancellationToken = default)
    {
        var url = $"/repos/{owner}/{repo}";

        var response = await httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<GithubRepositoryResponse>(JsonOptions, cancellationToken);
    }
}
