using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class KafkaRawUpdateConsumerService(
    IOptions<KafkaOptions> options,
    IUpdateValidator validator,
    IUpdateProcessor processor,
    IProcessedUpdateProducer processedUpdateProducer,
    IDeadLetterProducer deadLetterProducer,
    ISchemaRegistryClient schemaRegistry,
    ILogger<KafkaRawUpdateConsumerService> logger
) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly KafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        };

        var avroDeserializerConfig = new AvroDeserializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };
        var avroDeserializer = new AvroDeserializer<RawLinkUpdateEvent>(schemaRegistry, avroDeserializerConfig).AsSyncOverAsync();

        using var consumer = new ConsumerBuilder<string, RawLinkUpdateEvent>(consumerConfig).SetValueDeserializer(avroDeserializer).Build();
        consumer.Subscribe(_options.RawTopicName);

        logger.LogInformation("AI Agent начал чтение Kafka topic {Topic}.", _options.RawTopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, RawLinkUpdateEvent>? consumeResult = null;

                try
                {
                    consumeResult = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException consumeException)
                {
                    logger.LogError(consumeException, "Ошибка десериализации Avro raw update. Сообщение будет отправлено в DLQ.");

                    var rawRecord = consumeException.ConsumerRecord;
                    if (rawRecord?.Message == null)
                    {
                        continue;
                    }

                    var key = DecodeKafkaKey(rawRecord.Message.Key, rawRecord.TopicPartitionOffset.ToString());
                    var rawPayload = EncodeKafkaPayload(rawRecord.Message.Value);
                    await deadLetterProducer.SendAsync(key, rawPayload, rawRecord.Message.Headers, DeadLetterReasons.DeserializationError, consumeException.Message, stoppingToken);
                    consumer.Commit([new TopicPartitionOffset(rawRecord.TopicPartition, rawRecord.Offset + 1)]);
                    continue;
                }

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var handled = await HandleMessageAsync(consumeResult, stoppingToken);
                if (handled)
                {
                    consumer.Commit(consumeResult);
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Kafka consumer AI Agent останавливается.");
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task<bool> HandleMessageAsync(ConsumeResult<string, RawLinkUpdateEvent> consumeResult, CancellationToken cancellationToken)
    {
        var update = consumeResult.Message.Value;
        var validationResult = validator.Validate(update);
        var payloadForDlq = CreateDlqPayload(update);
        var key = string.IsNullOrWhiteSpace(consumeResult.Message.Key) ? consumeResult.TopicPartitionOffset.ToString() : consumeResult.Message.Key;

        if (!validationResult.IsValid)
        {
            logger.LogError("Некорректное raw update сообщение {Key} (event {EventId}): {ValidationError}. Сообщение будет отправлено в DLQ.", key, update?.EventId, validationResult.Message);
            await deadLetterProducer.SendAsync(key, payloadForDlq, consumeResult.Message.Headers, DeadLetterReasons.ValidationError, validationResult.Message, cancellationToken);
            return true;
        }

        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
        {
            try
            {
                var processedUpdate = await processor.ProcessAsync(update, cancellationToken);
                if (processedUpdate != null)
                {
                    await processedUpdateProducer.SendAsync(processedUpdate, consumeResult.Message.Headers, cancellationToken);
                    logger.LogInformation("Raw update {Id} (event {EventId}) обработан и отправлен в processed topic.", update.Id, update.EventId);
                }

                return true;
            }
            catch (Exception processingException) when (processingException is not OperationCanceledException)
            {
                logger.LogWarning(
                    processingException,
                    "Попытка {Attempt} из {MaxAttempts} обработать raw update {Key} (event {EventId}) завершилась ошибкой: {ErrorMessage}.",
                    attempt,
                    _options.MaxRetryCount,
                    key,
                    update.EventId,
                    processingException.Message
                );

                if (attempt < _options.MaxRetryCount)
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), cancellationToken);
                }
            }
        }

        logger.LogError("Исчерпано количество попыток обработки raw update {Key} (event {EventId}). Сообщение будет отправлено в DLQ.", key, update.EventId);
        await deadLetterProducer.SendAsync(key, payloadForDlq, consumeResult.Message.Headers, DeadLetterReasons.ProcessingMaxRetriesExceeded, null, cancellationToken);
        return true;
    }

    private static string DecodeKafkaKey(byte[]? key, string fallback)
    {
        return key is { Length: > 0 } ? Encoding.UTF8.GetString(key) : fallback;
    }

    private static string EncodeKafkaPayload(byte[]? payload)
    {
        return payload is { Length: > 0 } ? Convert.ToBase64String(payload) : string.Empty;
    }

    private static string CreateDlqPayload(RawLinkUpdateEvent? update)
    {
        if (update == null)
        {
            return DeadLetterPayloads.Null;
        }

        return JsonSerializer.Serialize(
            new
            {
                update.Id,
                update.Url,
                update.Description,
                update.Author,
                update.TgChatIds,
                EventId = update.EventId?.ToString(),
            },
            JsonOptions
        );
    }
}
