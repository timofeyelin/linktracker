using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public class KafkaMessageSender : IMessageSender, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly string _topic;

    public KafkaMessageSender(IOptions<KafkaOptions> options)
    {
        var config = new ProducerConfig { BootstrapServers = options.Value.BootstrapServers };
        _producer = new ProducerBuilder<string, string>(config).Build();
        _topic = options.Value.TopicName;
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(10));
        _producer.Dispose();
    }

    public async Task SendAsync(LinkUpdate update, Guid eventId, CancellationToken cancellationToken = default)
    {
        var headers = new Headers { { "eventId", Encoding.UTF8.GetBytes(eventId.ToString()) } };

        var message = new Message<string, string> { Key = update.Id.ToString(), Value = JsonSerializer.Serialize(update), Headers = headers };

        await _producer.ProduceAsync(_topic, message, cancellationToken);
    }
}