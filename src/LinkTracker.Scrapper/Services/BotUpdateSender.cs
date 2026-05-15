using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Services;

public class BotUpdateSender(IBotClient botClient, ILogger<BotUpdateSender> logger) : IHttpNotificationSender
{
    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Отправка уведомления для ссылки {Url} в {ChatCount} чатов", update.Url, update.ChatIds.Length);

        await botClient.SendUpdateAsync(update with { EventId = eventId }, cancellationToken);

        logger.LogDebug("Уведомление для {Url} успешно отправлено", update.Url);
    }
}
