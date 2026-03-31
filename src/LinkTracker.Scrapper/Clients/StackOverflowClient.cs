using System.Net;
using System.Text.Json;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.DTO;

namespace LinkTracker.Scrapper.Clients;

public class StackOverflowClient(HttpClient httpClient) : IStackOverflowClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<StackOverflowResponse?> GetQuestionAsync(long questionId, CancellationToken cancellationToken = default)
    {
        var url = $"/2.3/questions/{questionId}?site=stackoverflow";

        var response = await httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<StackOverflowResponse>(JsonOptions, cancellationToken);
    }
}
