using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Services;

public class KafkaConsumerService(
    IServiceProvider serviceProvider,
    IOptions<KafkaOptions> options,
    ILogger<KafkaConsumerService> logger,
    IIdempotencyService idempotencyService,
    ISchemaRegistryClient schemaRegistry
) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly KafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var producerConfig = new ProducerConfig { BootstrapServers = _options.BootstrapServers };
        using var dlqProducer = new ProducerBuilder<string, string>(producerConfig).Build();

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        };

        await RunConsumerAsync(consumerConfig, dlqProducer, stoppingToken);
    }

    private async Task RunConsumerAsync(ConsumerConfig config, IProducer<string, string> dlqProducer, CancellationToken stoppingToken)
    {
        var avroDeserializerConfig = new AvroDeserializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };
        var avroDeserializer = new AvroDeserializer<ProcessedLinkUpdateEvent>(schemaRegistry, avroDeserializerConfig).AsSyncOverAsync();

        using var consumer = new ConsumerBuilder<string, ProcessedLinkUpdateEvent>(config).SetValueDeserializer(avroDeserializer).Build();
        consumer.Subscribe(_options.TopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, ProcessedLinkUpdateEvent>? consumeResult = null;

                try
                {
                    consumeResult = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException consumeException)
                {
                    logger.LogError(consumeException, "Ошибка десериализации Avro. Сообщение будет отправлено в DLQ.");

                    var rawRecord = consumeException.ConsumerRecord;
                    if (rawRecord?.Message == null)
                    {
                        continue;
                    }

                    var key = DecodeKafkaKey(rawRecord.Message.Key, rawRecord.TopicPartitionOffset.ToString());
                    var rawPayload = EncodeKafkaPayload(rawRecord.Message.Value);
                    await SendToDlqAsync(dlqProducer, key, rawPayload, rawRecord.Message.Headers, DeadLetterReasons.DeserializationError);
                    consumer.Commit([new TopicPartitionOffset(rawRecord.TopicPartition, rawRecord.Offset + 1)]);
                    continue;
                }

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var update = ProcessedUpdateMapper.Map(consumeResult.Message.Value);
                var payload = CreateDlqPayload(consumeResult.Message.Value);
                var handled = await HandleUpdateAsync(dlqProducer, update, consumeResult.Message.Key, payload, consumeResult.Message.Headers, stoppingToken);
                if (handled)
                {
                    consumer.Commit(consumeResult);
                }
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task<bool> HandleUpdateAsync(IProducer<string, string> dlqProducer, LinkUpdate? update, string key, string payloadForDlq, Headers? headers, CancellationToken stoppingToken)
    {
        try
        {
            if (update == null || update.Id < 0 || string.IsNullOrWhiteSpace(update.Url) || string.IsNullOrWhiteSpace(update.Description) || update.ChatIds.Length == 0)
            {
                logger.LogError("Ошибка данных. Отправка в DLQ.");
                await SendToDlqAsync(dlqProducer, key, payloadForDlq, headers, DeadLetterReasons.ValidationError);
                return true;
            }

            var eventId = ExtractEventId(update, headers);
            if (!string.IsNullOrEmpty(eventId) && await idempotencyService.IsProcessedAsync(eventId, stoppingToken))
            {
                logger.LogInformation("Идемпотентность: сообщение {EventId} уже было обработано. Пропускаем дубликат.", eventId);
                return true;
            }

            var success = false;
            for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
            {
                try
                {
                    await ProcessUpdateAsync(update, stoppingToken);
                    success = true;
                    break;
                }
                catch (Exception processingException) when (processingException is not OperationCanceledException)
                {
                    logger.LogWarning("Попытка {Attempt} не удалась: {Message}.", attempt, processingException.Message);
                    if (attempt < _options.MaxRetryCount)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), stoppingToken);
                    }
                }
            }

            if (!success)
            {
                logger.LogError("Исчерпано количество попыток ({Max}). Отправка в DLQ.", _options.MaxRetryCount);
                await SendToDlqAsync(dlqProducer, key, payloadForDlq, headers, DeadLetterReasons.BusinessLogicMaxRetriesExceeded);
                return true;
            }

            if (!string.IsNullOrEmpty(eventId))
            {
                await idempotencyService.MarkAsProcessedAsync(eventId, stoppingToken);
            }

            return true;
        }
        catch (ProduceException<string, string> produceException)
        {
            logger.LogCritical(produceException, "Критическая ошибка: недоступен DLQ топик. Остановка consumer.");
            throw;
        }
        catch (Exception unexpectedException) when (unexpectedException is not OperationCanceledException)
        {
            logger.LogCritical(unexpectedException, "Непредвиденная системная ошибка при обработке Kafka-сообщения.");
            throw;
        }
    }

    private async Task ProcessUpdateAsync(LinkUpdate update, CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<NotificationQueue>();

        var messageText = UpdateMessageFormatter.Format(update);

        foreach (var chatId in update.ChatIds)
        {
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), ct);
        }
    }

    private async Task SendToDlqAsync(IProducer<string, string> dlqProducer, string key, string payload, Headers? originalHeaders, string reason)
    {
        var headers = CopyHeaders(originalHeaders);
        headers.Add(DeadLetterHeaders.Reason, Encoding.UTF8.GetBytes(reason));

        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers,
        };

        await dlqProducer.ProduceAsync(_options.DlqTopicName, message);
        logger.LogInformation("Сообщение успешно перемещено в DLQ топик: {DlqTopic}", _options.DlqTopicName);
    }

    private static string? ExtractEventId(LinkUpdate update, Headers? headers)
    {
        if (update.EventId is { } eventId)
        {
            return eventId.ToString();
        }

        if (headers != null && headers.TryGetLastBytes(KafkaHeaders.EventId, out var eventIdBytes))
        {
            return Encoding.UTF8.GetString(eventIdBytes);
        }

        return null;
    }

    private static Headers CopyHeaders(Headers? originalHeaders)
    {
        var headers = new Headers();
        if (originalHeaders == null)
        {
            return headers;
        }

        foreach (var header in originalHeaders)
        {
            headers.Add(header.Key, header.GetValueBytes());
        }

        return headers;
    }

    private static string DecodeKafkaKey(byte[]? key, string fallback)
    {
        return key is { Length: > 0 } ? Encoding.UTF8.GetString(key) : fallback;
    }

    private static string EncodeKafkaPayload(byte[]? payload)
    {
        return payload is { Length: > 0 } ? Convert.ToBase64String(payload) : string.Empty;
    }

    private static string CreateDlqPayload(ProcessedLinkUpdateEvent update)
    {
        return JsonSerializer.Serialize(
            new
            {
                update.Id,
                update.Url,
                update.Description,
                update.TgChatIds,
                update.Priority,
                EventId = update.EventId?.ToString(),
            },
            JsonOptions
        );
    }
}
