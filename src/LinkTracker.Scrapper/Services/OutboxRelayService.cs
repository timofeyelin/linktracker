using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Services;

public class OutboxRelayService(IServiceProvider serviceProvider, ILogger<OutboxRelayService> logger) : BackgroundService
{
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Outbox Relay Worker успешно запущен и готов к пересылке сообщений.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxBatchAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Критическая ошибка в цикле Outbox Relay. Повтор через {Interval}...", _pollInterval);
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private async Task ProcessOutboxBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var messageSender = scope.ServiceProvider.GetRequiredService<IMessageSender>();

        await unitOfWork.BeginAsync(cancellationToken);

        var messages = await unitOfWork.Outboxes.GetUnprocessedMessagesAsync(50, cancellationToken);

        if (messages.Count == 0)
        {
            await unitOfWork.CommitAsync(cancellationToken);
            return;
        }

        logger.LogInformation("Outbox: Найдено {Count} неотправленных сообщений. Начинаем пересылку...", messages.Count);

        foreach (var message in messages)
        {
            try
            {
                var linkUpdate = JsonSerializer.Deserialize<LinkUpdate>(message.Payload);
                if (linkUpdate == null)
                {
                    throw new Exception("Не удалось десериализовать Payload.");
                }

                await messageSender.SendAsync(linkUpdate, message.Id, cancellationToken);

                await unitOfWork.Outboxes.MarkAsProcessedAsync(message.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox: Ошибка отправки сообщения {MessageId} в брокер. Сообщение останется неотправленным и будет повторено.", message.Id);
            }
        }

        await unitOfWork.CommitAsync(cancellationToken);
    }
}
