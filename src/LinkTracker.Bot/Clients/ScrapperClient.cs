using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTOs;

namespace LinkTracker.Bot.Clients;

public class ScrapperClient : IScrapperClient
{
    private readonly HttpClient _httpClient;

    public ScrapperClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task RegisterChatAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsync($"/tg-chat/{id}", null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteChatAsync(long id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"/tg-chat/{id}", cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ListLinksResponse> GetLinksAsync(long tgChatId, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/links");
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ListLinksResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать ListLinksResponse");
    }

    public async Task<LinkResponse> AddLinkAsync(long tgChatId, AddLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/links");
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
    }

    public async Task<LinkResponse> RemoveLinkAsync(long tgChatId, RemoveLinkRequest requestBody, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/links");
        request.Headers.Add("Tg-Chat-Id", tgChatId.ToString());
        request.Content = JsonContent.Create(requestBody);

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LinkResponse>(cancellationToken);
        return result ?? throw new InvalidOperationException("Не удалось десериализовать LinkResponse");
    }
}