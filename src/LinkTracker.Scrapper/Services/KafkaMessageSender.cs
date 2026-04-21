using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public class KafkaMessageSender(IOptions<KafkaOptions> options):IMessageSender
{
    public async Task SendAsync(LinkUpdate update, CancellationToken cancellationToken = default)
    {
        var config = new ProducerConfig { BootstrapServers = options.Value.BootstrapServers };
        using var producer = new ProducerBuilder<string, string>(config).Build();
        
        var message = JsonSerializer.Serialize(update);
        await producer.ProduceAsync("updates-topic", new Message<string, string> { Value = message }, cancellationToken);
    }
}