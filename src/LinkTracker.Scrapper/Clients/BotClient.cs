using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTOs;

namespace LinkTracker.Scrapper.Clients;

public class BotClient(HttpClient httpClient) : IBotClient
{
    public async Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync("/updates", update, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}