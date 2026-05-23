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
    IProcessedUpdatePublisher processedUpdatePublisher,
    IDeadLetterProducer deadLetterProducer,
    ISchemaRegistryClient schemaRegistry,
    ILogger<KafkaRawUpdateConsumerService> logger
) : BackgroundService
{
    private static readonly TimeSpan ConsumeTimeout = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(10);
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
        var commitTracker = new CommitOffsetTracker();

        consumer.Subscribe(_options.RawTopicName);
        logger.LogInformation("AI Agent начал чтение Kafka topic {Topic}.", _options.RawTopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var flushedOffsets = await FlushDueUpdatesAsync(stoppingToken);
                CommitCompletedOffsets(consumer, commitTracker, flushedOffsets);

                ConsumeResult<string, RawLinkUpdateEvent>? consumeResult = null;

                try
                {
                    consumeResult = consumer.Consume(ConsumeTimeout);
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

                    commitTracker.Track(rawRecord.TopicPartitionOffset);
                    CommitCompletedOffsets(consumer, commitTracker, [rawRecord.TopicPartitionOffset]);
                    continue;
                }

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                commitTracker.Track(consumeResult.TopicPartitionOffset);

                var completedOffsets = await HandleMessageAsync(consumeResult, stoppingToken);
                CommitCompletedOffsets(consumer, commitTracker, completedOffsets);
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Kafka consumer AI Agent останавливается.");
        }
        finally
        {
            using var shutdownCts = new CancellationTokenSource(ShutdownFlushTimeout);
            var flushedOffsets = await processedUpdatePublisher.FlushAsync(shutdownCts.Token);
            CommitCompletedOffsets(consumer, commitTracker, flushedOffsets);
            consumer.Close();
        }
    }

    private async Task<IReadOnlyCollection<TopicPartitionOffset>> HandleMessageAsync(ConsumeResult<string, RawLinkUpdateEvent> consumeResult, CancellationToken cancellationToken)
    {
        var update = consumeResult.Message.Value;
        var validationResult = validator.Validate(update);
        var payloadForDlq = CreateDlqPayload(update);
        var key = string.IsNullOrWhiteSpace(consumeResult.Message.Key) ? consumeResult.TopicPartitionOffset.ToString() : consumeResult.Message.Key;

        if (!validationResult.IsValid)
        {
            logger.LogError(
                "Некорректное raw update сообщение {Key} (event {EventId}): {ValidationError}. Сообщение будет отправлено в DLQ.",
                key,
                update?.EventId,
                validationResult.Message
            );

            await deadLetterProducer.SendAsync(key, payloadForDlq, consumeResult.Message.Headers, DeadLetterReasons.ValidationError, validationResult.Message, cancellationToken);
            return [consumeResult.TopicPartitionOffset];
        }

        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
        {
            try
            {
                var processedUpdate = await processor.ProcessAsync(update, cancellationToken);
                if (processedUpdate == null)
                {
                    logger.LogInformation("Raw update {Id} (event {EventId}) отфильтрован и не будет опубликован.", update.Id, update.EventId);
                    return [consumeResult.TopicPartitionOffset];
                }

                var completedOffsets = await processedUpdatePublisher.PublishAsync(processedUpdate, consumeResult.Message.Headers, consumeResult.TopicPartitionOffset, key, payloadForDlq, cancellationToken);
                logger.LogInformation("Raw update {Id} (event {EventId}) обработан и передан в буфер группировки.", update.Id, update.EventId);

                return completedOffsets;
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

        logger.LogError(
            "Исчерпано количество попыток обработки raw update {Key} (event {EventId}). Сообщение будет отправлено в DLQ.",
            key,
            update.EventId
        );

        await deadLetterProducer.SendAsync(key, payloadForDlq, consumeResult.Message.Headers, DeadLetterReasons.ProcessingMaxRetriesExceeded, null, cancellationToken);
        return [consumeResult.TopicPartitionOffset];
    }

    private async Task<IReadOnlyCollection<TopicPartitionOffset>> FlushDueUpdatesAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
        {
            try
            {
                return await processedUpdatePublisher.FlushDueAsync(cancellationToken);
            }
            catch (Exception publishException) when (publishException is not OperationCanceledException)
            {
                logger.LogWarning(
                    publishException,
                    "Попытка {Attempt} из {MaxAttempts} опубликовать сгруппированное обновление завершилась ошибкой: {ErrorMessage}.",
                    attempt,
                    _options.MaxRetryCount,
                    publishException.Message
                );

                if (attempt < _options.MaxRetryCount)
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), cancellationToken);
                }
            }
        }

        var discardedUpdates = processedUpdatePublisher.DiscardDue();
        var completedOffsets = new List<TopicPartitionOffset>(discardedUpdates.Count);

        foreach (var discardedUpdate in discardedUpdates)
        {
            await deadLetterProducer.SendAsync(
                discardedUpdate.Key,
                discardedUpdate.Payload,
                discardedUpdate.Headers,
                DeadLetterReasons.ProcessingMaxRetriesExceeded,
                "Не удалось опубликовать сгруппированное processed update сообщение после всех попыток.",
                cancellationToken
            );

            completedOffsets.Add(discardedUpdate.SourceOffset);
        }

        return completedOffsets;
    }

    private static void CommitCompletedOffsets(IConsumer<string, RawLinkUpdateEvent> consumer, CommitOffsetTracker commitTracker, IEnumerable<TopicPartitionOffset> completedOffsets)
    {
        var committableOffsets = completedOffsets.SelectMany(commitTracker.MarkCompleted).ToArray();
        if (committableOffsets.Length > 0)
        {
            consumer.Commit(committableOffsets);
        }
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

    private sealed class CommitOffsetTracker
    {
        private readonly Dictionary<TopicPartition, PartitionOffsetState> _states = [];

        public void Track(TopicPartitionOffset offset)
        {
            var state = GetState(offset.TopicPartition);
            state.Track(offset.Offset.Value);
        }

        public IReadOnlyCollection<TopicPartitionOffset> MarkCompleted(TopicPartitionOffset offset)
        {
            var state = GetState(offset.TopicPartition);
            return state.MarkCompleted(offset.Offset.Value);
        }

        private PartitionOffsetState GetState(TopicPartition topicPartition)
        {
            if (!_states.TryGetValue(topicPartition, out var state))
            {
                state = new PartitionOffsetState(topicPartition);
                _states.Add(topicPartition, state);
            }

            return state;
        }
    }

    private sealed class PartitionOffsetState(TopicPartition topicPartition)
    {
        private readonly SortedSet<long> _completedOffsets = [];
        private long? _nextOffsetToCommit;

        public void Track(long offset)
        {
            _nextOffsetToCommit ??= offset;
        }

        public IReadOnlyCollection<TopicPartitionOffset> MarkCompleted(long offset)
        {
            Track(offset);
            _completedOffsets.Add(offset);

            var nextOffset = _nextOffsetToCommit!.Value;
            while (_completedOffsets.Remove(nextOffset))
            {
                nextOffset++;
            }

            if (nextOffset == _nextOffsetToCommit.Value)
            {
                return [];
            }

            _nextOffsetToCommit = nextOffset;
            return [new TopicPartitionOffset(topicPartition, new Offset(nextOffset))];
        }
    }
}
