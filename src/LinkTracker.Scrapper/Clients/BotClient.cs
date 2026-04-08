using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Clients;

public class BotClient(HttpClient httpClient, ILogger<BotClient> logger) : IBotClient
{
    public async Task SendUpdateAsync(LinkUpdate update, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Начата отправка уведомления об обновлении ссылки {Url} для {ChatCount} чатов",
            update.Url, update.ChatIds.Length);

        var response = await httpClient.PostAsJsonAsync("/updates", update, cancellationToken);

        response.EnsureSuccessStatusCode();

        logger.LogInformation("Уведомление об обновлении ссылки {Url} успешно доставлено", update.Url);
    }
}