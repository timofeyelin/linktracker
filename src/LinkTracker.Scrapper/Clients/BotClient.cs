using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class BotClient : IBotClient
{
    private readonly HttpClient _httpClient;

    public BotClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("/updates", update, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}