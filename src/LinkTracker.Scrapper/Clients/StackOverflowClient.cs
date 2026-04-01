using System.Net;
using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Clients;

public class StackOverflowClient(HttpClient httpClient) : IStackOverflowClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<StackOverflowResponse?> GetQuestionAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2 ||
            !segments[0].Equals("questions", StringComparison.OrdinalIgnoreCase) ||
            !long.TryParse(segments[1], out var questionId))
        {
            return null;
        }

        var apiUrl = $"/2.3/questions/{questionId}?site=stackoverflow";
        var response = await httpClient.GetAsync(apiUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<StackOverflowResponse>(JsonOptions, cancellationToken);
    }
}