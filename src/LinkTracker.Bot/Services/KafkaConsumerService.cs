using System.Net;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Options;
using LinkTracker.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Services;

public class KafkaConsumerService(IServiceProvider serviceProvider, IOptions<KafkaOptions> options, ILogger<KafkaConsumerService> logger, IIdempotencyService idempotencyService, ISchemaRegistryClient schemaRegistry) : BackgroundService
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
            EnableAutoCommit = false,
        };

        var avroDeserializerConfig = new AvroDeserializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };

        var avroDeserializer = new AvroDeserializer<LinkUpdateEvent>(schemaRegistry, avroDeserializerConfig).AsSyncOverAsync();

        using var consumer = new ConsumerBuilder<string, LinkUpdateEvent>(config).SetValueDeserializer(avroDeserializer).Build();

        consumer.Subscribe(_options.TopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, LinkUpdateEvent>? consumeResult = null;

                try
                {
                    consumeResult = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException e)
                {
                    logger.LogError(e, "Ошибка десериализации Avro. Сообщение будет отправлено в DLQ.");

                    var rawRecord = e.ConsumerRecord;
                    if (rawRecord?.Message == null)
                    {
                        continue;
                    }

                    var key = DecodeKafkaKey(rawRecord.Message.Key, rawRecord.TopicPartitionOffset.ToString());
                    var payload = EncodeKafkaPayload(rawRecord.Message.Value);
                    await SendToDlqAsync(dlqProducer, key, payload, rawRecord.Message.Headers, "Deserialization Error");
                    consumer.Commit([new TopicPartitionOffset(rawRecord.TopicPartition, rawRecord.Offset + 1)]);
                    continue;
                }

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var avroData = consumeResult.Message.Value;

                try
                {
                    LinkUpdate? update = null;
                    var validationFailed = false;

                    if (avroData == null || string.IsNullOrEmpty(avroData.url))
                    {
                        validationFailed = true;
                    }
                    else
                    {
                        update = new LinkUpdate
                        {
                            Id = avroData.id,
                            Url = avroData.url,
                            Description = avroData.description,
                            ChatIds = avroData.tgChatIds?.ToArray() ?? [],
                        };
                    }

                    if (validationFailed)
                    {
                        logger.LogError("Ошибка данных. Отправка в DLQ.");
                        var badPayload = JsonSerializer.Serialize(avroData);
                        await SendToDlqAsync(dlqProducer, consumeResult.Message.Key, badPayload, consumeResult.Message.Headers, "Validation Error");
                    }
                    else
                    {
                        string? eventId = null;
                        if (consumeResult.Message.Headers != null && consumeResult.Message.Headers.TryGetLastBytes("eventId", out var eventIdBytes))
                        {
                            eventId = Encoding.UTF8.GetString(eventIdBytes);
                        }

                        if (!string.IsNullOrEmpty(eventId))
                        {
                            if (await idempotencyService.IsProcessedAsync(eventId, stoppingToken))
                            {
                                logger.LogInformation("Идемпотентность: Сообщение {EventId} уже было обработано. Пропускаем дубликат.", eventId);
                                consumer.Commit(consumeResult);
                                continue;
                            }
                        }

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
                            var payload = JsonSerializer.Serialize(update);
                            await SendToDlqAsync(dlqProducer, consumeResult.Message.Key, payload, consumeResult.Message.Headers, "Business Logic Max Retries Exceeded");
                        }
                        else if (!string.IsNullOrEmpty(eventId))
                        {
                            await idempotencyService.MarkAsProcessedAsync(eventId, stoppingToken);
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

        var safeUrl = WebUtility.HtmlEncode(update.Url);
        var messageText = $"<b>Обновление!</b>\n\n{safeUrl}";

        foreach (var chatId in update.ChatIds)
        {
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), ct);
        }
    }

    private async Task SendToDlqAsync(IProducer<string, string> dlqProducer, string key, string payload, Headers? originalHeaders, string reason)
    {
        var headers = originalHeaders ?? new Headers();
        headers.Add("x-dead-letter-reason", Encoding.UTF8.GetBytes(reason));

        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers,
        };

        await dlqProducer.ProduceAsync(_options.DlqTopicName, message);
        logger.LogInformation("Сообщение успешно перемещено в DLQ топик: {DlqTopic}", _options.DlqTopicName);
    }

    private static string DecodeKafkaKey(byte[]? key, string fallback)
    {
        return key is { Length: > 0 } ? Encoding.UTF8.GetString(key) : fallback;
    }

    private static string EncodeKafkaPayload(byte[]? payload)
    {
        return payload is { Length: > 0 } ? Convert.ToBase64String(payload) : string.Empty;
    }
}
