using System.Net;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class StackOverflowClient(HttpClient httpClient) : IStackOverflowClient
{
    public async Task<StackOverflowResponse?> GetQuestionAsync(long questionId, CancellationToken cancellationToken = default)
    {
        var url = $"/2.3/questions/{questionId}?site=stackoverflow";

        var response = await httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<StackOverflowResponse>(cancellationToken);
    }
}