using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace LinkTracker.Scrapper.Services;

public class FallbackMessageSender(IHttpNotificationSender httpSender, IKafkaNotificationSender kafkaSender, ILogger<FallbackMessageSender> logger) : IMessageSender
{
    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        try
        {
            await httpSender.SendAsync(update, eventId, cancellationToken);
        }
        catch (Exception ex) when (IsHttpTransportFailure(ex))
        {
            logger.LogWarning(ex, "HTTP-транспорт уведомлений недоступен. Используется резервная отправка через Kafka. EventId: {EventId}", eventId);

            await kafkaSender.SendAsync(update, eventId, cancellationToken);
        }
    }

    private static bool IsHttpTransportFailure(Exception ex)
    {
        return ex is HttpRequestException or TaskCanceledException or TimeoutRejectedException or BrokenCircuitException;
    }
}
