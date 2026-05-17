using LinkTracker.Messaging.Contracts;

namespace LinkTracker.Scrapper.Options;

public record KafkaOptions
{
    public string BootstrapServers { get; init; } = KafkaDefaults.BootstrapServers;
    public string TopicName { get; init; } = KafkaTopicNames.RawUpdates;
    public string? SchemaRegistryUrl { get; init; } = KafkaDefaults.SchemaRegistryUrl;
    public string Acks { get; init; } = KafkaAcks.All;
    public int MessageSendMaxRetries { get; init; } = 5;
    public bool EnableIdempotence { get; init; } = true;
}
