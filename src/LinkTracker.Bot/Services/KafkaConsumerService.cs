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
        var config = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest 
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(_options.TopicName);

        logger.LogInformation("Kafka Consumer запущен. Ожидание сообщений в топике {Topic}", _options.TopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var consumeResult = consumer.Consume(stoppingToken);

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                logger.LogInformation("Получено сообщение из Kafka: {Value}", consumeResult.Message.Value);

                try
                {
                    var update = JsonSerializer.Deserialize<LinkUpdate>(consumeResult.Message.Value);

                    if (update != null)
                    {
                        using var scope = serviceProvider.CreateScope();
                        
                        var queue = scope.ServiceProvider.GetRequiredService<NotificationQueue>();

                        var safeUrl = System.Net.WebUtility.HtmlEncode(update.Url);
                        var safeDescription = System.Net.WebUtility.HtmlEncode(update.Description);
                        var messageText = $"<b>Обновление по отслеживаемой ссылке!</b>\n\n<a href=\"{safeUrl}\">{safeUrl}</a>\n\n<i>{safeDescription}</i>";

                        foreach (var chatId in update.ChatIds)
                        {
                            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), stoppingToken);
                        }
                        
                        logger.LogInformation("Сообщение {Id} успешно обработано. Уведомления поставлены в очередь.", update.Id);
                    }
                }
                catch (JsonException ex)
                {
                    logger.LogError(ex, "Ошибка десериализации сообщения из Kafka");
                    // отправка в DLQ
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Ошибка обработки сообщения бизнес-логикой");
                    // ретраи
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Kafka Consumer остановлен");
        }
        finally
        {
            consumer.Close();
        }
    }
}