using System.Text.Json;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public class OutboxRelayService(IServiceProvider serviceProvider, IOptions<OutboxOptions> options, ILogger<OutboxRelayService> logger) : BackgroundService
{
    private readonly OutboxOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Фоновая обработка outbox запущена.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxBatchAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка цикла обработки outbox. Следующая попытка через {Interval}.", _options.PollInterval);
            }

            await Task.Delay(_options.PollInterval, stoppingToken);
        }
    }

    private async Task ProcessOutboxBatchAsync(CancellationToken cancellationToken)
    {
        var messages = await LoadBatchAsync(cancellationToken);

        if (messages.Count == 0)
        {
            return;
        }

        logger.LogInformation("В outbox найдено сообщений для отправки: {Count}.", messages.Count);

        foreach (var message in messages)
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                var messageSender = scope.ServiceProvider.GetRequiredService<IMessageSender>();

                var linkUpdate = JsonSerializer.Deserialize<LinkUpdate>(message.Payload);
                if (linkUpdate == null)
                {
                    throw new InvalidOperationException($"Не удалось десериализовать payload outbox-сообщения {message.Id}.");
                }

                await messageSender.SendAsync(linkUpdate, message.Id, cancellationToken);
                await MarkProcessedAsync(message.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Не удалось отправить outbox-сообщение {MessageId}. Сообщение будет обработано повторно.", message.Id);
                await MarkFailedAsync(message.Id, ex.Message, cancellationToken);
            }
        }
    }

    private async Task<List<OutboxMessage>> LoadBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await unitOfWork.BeginAsync(cancellationToken);
        var messages = await unitOfWork.Outboxes.GetUnprocessedMessagesAsync(_options.BatchSize, _options.MaxAttempts, _options.LockTtl, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        return messages;
    }

    private async Task MarkProcessedAsync(Guid messageId, CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await unitOfWork.BeginAsync(cancellationToken);
        await unitOfWork.Outboxes.MarkAsProcessedAsync(messageId, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
    }

    private async Task MarkFailedAsync(Guid messageId, string error, CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await unitOfWork.BeginAsync(cancellationToken);
        await unitOfWork.Outboxes.MarkAsFailedAsync(messageId, error, _options.MaxAttempts, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
    }
}
