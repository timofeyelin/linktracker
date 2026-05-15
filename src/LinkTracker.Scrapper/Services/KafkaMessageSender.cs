using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Contracts;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public class KafkaMessageSender : IKafkaNotificationSender, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IProducer<string, LinkUpdateEvent>? _avroProducer;
    private readonly IProducer<string, string>? _jsonProducer;
    private readonly KafkaMessageFormat _messageFormat;
    private readonly string _topic;

    public KafkaMessageSender(IOptions<KafkaOptions> options, ISchemaRegistryClient schemaRegistry)
    {
        var kafkaOptions = options.Value;
        _topic = kafkaOptions.TopicName;
        _messageFormat = kafkaOptions.MessageFormat;

        var config = new ProducerConfig
        {
            BootstrapServers = kafkaOptions.BootstrapServers,
            Acks = ParseAcks(kafkaOptions.Acks),
            EnableIdempotence = kafkaOptions.EnableIdempotence,
            MessageSendMaxRetries = Math.Max(0, kafkaOptions.MessageSendMaxRetries),
        };

        if (_messageFormat == KafkaMessageFormat.Avro)
        {
            var serializerConfig = new AvroSerializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };
            _avroProducer = new ProducerBuilder<string, LinkUpdateEvent>(config).SetValueSerializer(new AvroSerializer<LinkUpdateEvent>(schemaRegistry, serializerConfig)).Build();
        }
        else
        {
            _jsonProducer = new ProducerBuilder<string, string>(config).Build();
        }
    }

    public void Dispose()
    {
        _avroProducer?.Flush(TimeSpan.FromSeconds(10));
        _jsonProducer?.Flush(TimeSpan.FromSeconds(10));
        _avroProducer?.Dispose();
        _jsonProducer?.Dispose();
    }

    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        var updateWithEventId = update with { EventId = eventId };
        var headers = new Headers { { "eventId", Encoding.UTF8.GetBytes(eventId.ToString()) } };

        if (_messageFormat == KafkaMessageFormat.Avro)
        {
            var avroEvent = new LinkUpdateEvent
            {
                eventId = eventId.ToString(),
                id = update.Id,
                url = update.Url,
                description = update.Description,
                tgChatIds = update.ChatIds.ToList(),
            };

            var avroMessage = new Message<string, LinkUpdateEvent>
            {
                Key = update.Id.ToString(),
                Value = avroEvent,
                Headers = headers,
            };
            await _avroProducer!.ProduceAsync(_topic, avroMessage, cancellationToken);
            return;
        }

        var payload = JsonSerializer.Serialize(updateWithEventId, JsonOptions);
        var jsonMessage = new Message<string, string>
        {
            Key = update.Id.ToString(),
            Value = payload,
            Headers = headers,
        };
        await _jsonProducer!.ProduceAsync(_topic, jsonMessage, cancellationToken);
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
