using System.Text;
using Confluent.Kafka;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class KafkaUpdateProducer : IProcessedUpdateProducer, IDeadLetterProducer, IDisposable
{
    private readonly IProducer<string, string> _dlqProducer;
    private readonly ILogger<KafkaUpdateProducer> _logger;
    private readonly KafkaOptions _options;
    private readonly IProducer<string, ProcessedLinkUpdateEvent> _processedProducer;
    private bool _disposed;

    public KafkaUpdateProducer(IOptions<KafkaOptions> options, ISchemaRegistryClient schemaRegistry, ILogger<KafkaUpdateProducer> logger)
    {
        _options = options.Value;
        _logger = logger;

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            Acks = ParseAcks(_options.Acks),
            EnableIdempotence = _options.EnableIdempotence,
            MessageSendMaxRetries = Math.Max(0, _options.MessageSendMaxRetries),
        };

        var serializerConfig = new AvroSerializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };
        _processedProducer = new ProducerBuilder<string, ProcessedLinkUpdateEvent>(producerConfig).SetValueSerializer(new AvroSerializer<ProcessedLinkUpdateEvent>(schemaRegistry, serializerConfig)).Build();
        _dlqProducer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        TryFlush(_processedProducer);
        TryFlush(_dlqProducer);
        _processedProducer.Dispose();
        _dlqProducer.Dispose();
    }

    public async Task SendAsync(ProcessedLinkUpdateEvent update, Headers? originalHeaders, CancellationToken cancellationToken)
    {
        var message = new Message<string, ProcessedLinkUpdateEvent>
        {
            Key = update.Id.ToString(),
            Value = update,
            Headers = CopyHeaders(originalHeaders),
        };

        await _processedProducer.ProduceAsync(_options.ProcessedTopicName, message, cancellationToken);
        _logger.LogInformation("Processed update {Id} (event {EventId}) отправлен в Kafka topic {Topic}.", update.Id, update.EventId, _options.ProcessedTopicName);
    }

    public async Task SendAsync(string key, string payload, Headers? originalHeaders, string reason, string? errorMessage, CancellationToken cancellationToken)
    {
        var headers = CopyHeaders(originalHeaders);
        headers.Add(DeadLetterHeaders.Reason, Encoding.UTF8.GetBytes(reason));

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            headers.Add(DeadLetterHeaders.Error, Encoding.UTF8.GetBytes(errorMessage));
        }

        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers,
        };

        await _dlqProducer.ProduceAsync(_options.DlqTopicName, message, cancellationToken);
        _logger.LogInformation("Raw update {Key} отправлен в DLQ topic {Topic}. Причина: {Reason}.", key, _options.DlqTopicName, reason);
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

    private static Acks ParseAcks(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            KafkaAcks.All or KafkaAcks.AllCode => Acks.All,
            KafkaAcks.Leader or KafkaAcks.LeaderCode => Acks.Leader,
            KafkaAcks.None or KafkaAcks.NoneCode => Acks.None,
            _ => Acks.All,
        };
    }

    private static void TryFlush<TKey, TValue>(IProducer<TKey, TValue> producer)
    {
        try
        {
            producer.Flush(TimeSpan.FromSeconds(10));
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
