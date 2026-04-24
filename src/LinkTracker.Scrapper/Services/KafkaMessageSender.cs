using System.Text;
using Confluent.Kafka;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;
using LinkTracker.Contracts;

namespace LinkTracker.Scrapper.Services;

public class KafkaMessageSender : IMessageSender, IDisposable
{
    private readonly CachedSchemaRegistryClient _schemaRegistry;
    private readonly IProducer<string, LinkUpdateEvent> _producer;
    private readonly string _topic;

    public KafkaMessageSender(IOptions<KafkaOptions> options)
    {
        var schemaRegistryConfig = new SchemaRegistryConfig 
        { 
            Url = "http://localhost:8082" 
        };
        _schemaRegistry = new CachedSchemaRegistryClient(schemaRegistryConfig);
        
        var config = new ProducerConfig { BootstrapServers = options.Value.BootstrapServers };
        _producer = new ProducerBuilder<string, LinkUpdateEvent>(config)
            .SetValueSerializer(new AvroSerializer<LinkUpdateEvent>(_schemaRegistry))
            .Build();
            
        _topic = options.Value.TopicName;
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(10));
        _producer.Dispose();
        _schemaRegistry.Dispose();
    }

    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        var avroEvent = new LinkUpdateEvent
        {
            id = update.Id,
            url = update.Url,
            description = update.Description,
            tgChatIds = update.ChatIds.ToList()
        };
        
        var headers = new Headers { { "eventId", Encoding.UTF8.GetBytes(eventId.ToString()) } };

        var message = new Message<string, LinkUpdateEvent> 
        { 
            Key = update.Id.ToString(), 
            Value = avroEvent,
            Headers = headers 
        };

        await _producer.ProduceAsync(_topic, message, cancellationToken);
    }
}