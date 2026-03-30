using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTOs;

namespace LinkTracker.Bot.Clients;

public class ScrapperClient(HttpClient httpClient) : IScrapperClient
{
    public async Task RegisterChatAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsync($"/tg-chat/{id}", null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteChatAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.DeleteAsync($"/tg-chat/{id}", cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ListLinksResponse> GetLinksAsync(long tgChatId, string[]? tags = null, CancellationToken cancellationToken = default)
    {
        var url = "/links";

        if (tags != null && tags.Length > 0)
        {
            var queryString = string.Join("&", tags.Select(t => $"tags={Uri.EscapeDataString(t)}"));
            url = $"{url}?{queryString}";
        }

        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ListLinksResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать ListLinksResponse");
    }

    public async Task<LinkResponse> AddLinkAsync(long tgChatId, AddLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/links");
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
    }

    public async Task<LinkResponse> RemoveLinkAsync(long tgChatId, RemoveLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/links");
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
    }

    public async Task<bool> CheckLinkExistsAsync(long tgChatId, string url, CancellationToken cancellationToken = default)
    {
        var encodedUrl = Uri.EscapeDataString(url);
        var requestUrl = $"/links/check?url={encodedUrl}";

        var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());

        var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<bool>(cancellationToken);
        return result;
    }
}