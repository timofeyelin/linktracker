using System.Text;
using Confluent.Kafka;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Messaging.Contracts;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public class KafkaMessageSender : IKafkaNotificationSender, IDisposable
{
    private readonly IProducer<string, RawLinkUpdateEvent> _producer;
    private readonly string _topic;

    public KafkaMessageSender(IOptions<KafkaOptions> options, ISchemaRegistryClient schemaRegistry)
    {
        var kafkaOptions = options.Value;
        _topic = kafkaOptions.TopicName;

        var config = new ProducerConfig
        {
            BootstrapServers = kafkaOptions.BootstrapServers,
            Acks = ParseAcks(kafkaOptions.Acks),
            EnableIdempotence = kafkaOptions.EnableIdempotence,
            MessageSendMaxRetries = Math.Max(0, kafkaOptions.MessageSendMaxRetries),
        };

        var serializerConfig = new AvroSerializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };
        _producer = new ProducerBuilder<string, RawLinkUpdateEvent>(config).SetValueSerializer(new AvroSerializer<RawLinkUpdateEvent>(schemaRegistry, serializerConfig)).Build();
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(10));
        _producer.Dispose();
    }

    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        var rawEvent = new RawLinkUpdateEvent
        {
            Id = update.Id,
            Url = update.Url,
            Description = update.Description,
            Author = update.Author,
            TgChatIds = update.ChatIds,
            EventId = eventId,
        };

        var message = new Message<string, RawLinkUpdateEvent>
        {
            Key = update.Id.ToString(),
            Value = rawEvent,
            Headers = new Headers { { KafkaHeaders.EventId, Encoding.UTF8.GetBytes(eventId.ToString()) } },
        };

        await _producer.ProduceAsync(_topic, message, cancellationToken);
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
}
