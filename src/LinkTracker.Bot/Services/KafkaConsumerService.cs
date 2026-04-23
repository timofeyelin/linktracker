using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Services;

public class KafkaConsumerService(
    IServiceProvider serviceProvider,
    IOptions<KafkaOptions> options,
    ILogger<KafkaConsumerService> logger) : BackgroundService
{
    private readonly KafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        
        var producerConfig = new ProducerConfig { BootstrapServers = _options.BootstrapServers };
        using var dlqProducer = new ProducerBuilder<string, string>(producerConfig).Build();

        var config = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(_options.TopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var consumeResult = consumer.Consume(stoppingToken);
                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var rawMessage = consumeResult.Message.Value;

                try
                {
                    LinkUpdate? update = null;
                    bool validationFailed = false;

                    try
                    {
                        update = JsonSerializer.Deserialize<LinkUpdate>(rawMessage);
                        if (update == null || string.IsNullOrEmpty(update.Url))
                        {
                            validationFailed = true;
                        }
                    }
                    catch
                    {
                        validationFailed = true;
                    }

                    if (validationFailed)
                    {
                        logger.LogError("Ошибка данных. Отправка в DLQ.");
                        await SendToDlqAsync(dlqProducer, consumeResult.Message, "Serialization/Validation Error");
                    }
                    else
                    {
                        var success = false;
                        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
                        {
                            try
                            {
                                await ProcessUpdateAsync(update!, stoppingToken);
                                success = true;
                                break;
                            }
                            catch (Exception ex)
                            {
                                logger.LogWarning("Попытка {Attempt} не удалась: {Msg}. Рестарт...", attempt, ex.Message);
                                if (attempt < _options.MaxRetryCount)
                                {
                                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), stoppingToken);
                                }
                            }
                        }

                        if (!success)
                        {
                            logger.LogError("Исчерпано количество попыток ({Max}). Отправка в DLQ.", _options.MaxRetryCount);
                            await SendToDlqAsync(dlqProducer, consumeResult.Message, "Business Logic Max Retries Exceeded");
                        }
                    }
                    
                    consumer.Commit(consumeResult);
                }
                catch (ProduceException<string, string> ex)
                {
                    logger.LogCritical(ex, "Критическая ошибка: недоступен DLQ топик. Остановка консьюмера.");
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogCritical(ex, "Непредвиденная системная ошибка при обработке сообщения.");
                    throw;
                }
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task ProcessUpdateAsync(LinkUpdate update, CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<NotificationQueue>();

        var safeUrl = System.Net.WebUtility.HtmlEncode(update.Url);
        var messageText = $"<b>Обновление!</b>\n\n{safeUrl}";

        foreach (var chatId in update.ChatIds)
        {
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), ct);
        }
    }

    private async Task SendToDlqAsync(IProducer<string, string> dlqProducer, Message<string, string> message, string reason)
    {
        message.Headers ??= [];
        message.Headers.Add("x-dead-letter-reason", System.Text.Encoding.UTF8.GetBytes(reason));
        
        await dlqProducer.ProduceAsync(_options.DlqTopicName, message);
        logger.LogInformation("Сообщение успешно перемещено в DLQ топик: {DlqTopic}", _options.DlqTopicName);
    }
}