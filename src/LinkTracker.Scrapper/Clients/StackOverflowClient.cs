using System.Net;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class StackOverflowClient : IStackOverflowClient
{
    private readonly HttpClient _httpClient;

    public StackOverflowClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<StackOverflowResponse?> GetQuestionAsync(long questionId, CancellationToken cancellationToken = default)
    {
        var url = $"/2.3/questions/{questionId}?site=stackoverflow";

        var response = await _httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<StackOverflowResponse>(cancellationToken);
    }
}