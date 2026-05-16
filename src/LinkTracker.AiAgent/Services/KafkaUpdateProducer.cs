using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class KafkaUpdateProducer : IProcessedUpdateProducer, IDeadLetterProducer, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IProducer<string, string> _producer;
    private readonly KafkaOptions _options;
    private readonly ILogger<KafkaUpdateProducer> _logger;

    public KafkaUpdateProducer(IOptions<KafkaOptions> options, ILogger<KafkaUpdateProducer> logger)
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

        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(10));
        _producer.Dispose();
    }

    public async Task SendAsync(ProcessedLinkUpdateEvent update, Headers? originalHeaders, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(update, JsonOptions);
        var message = new Message<string, string>
        {
            Key = update.Id.ToString(),
            Value = payload,
            Headers = CopyHeaders(originalHeaders),
        };

        await _producer.ProduceAsync(_options.ProcessedTopicName, message, cancellationToken);
        _logger.LogInformation("Processed update {Id} отправлен в Kafka topic {Topic}.", update.Id, _options.ProcessedTopicName);
    }

    public async Task SendAsync(string key, string payload, Headers? originalHeaders, string reason, string? errorMessage, CancellationToken cancellationToken)
    {
        var headers = CopyHeaders(originalHeaders);
        headers.Add("x-dead-letter-reason", Encoding.UTF8.GetBytes(reason));

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            headers.Add("x-dead-letter-error", Encoding.UTF8.GetBytes(errorMessage));
        }

        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers,
        };

        await _producer.ProduceAsync(_options.DlqTopicName, message, cancellationToken);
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
            "all" or "-1" => Acks.All,
            "leader" or "1" => Acks.Leader,
            "none" or "0" => Acks.None,
            _ => Acks.All,
        };
    }
}
