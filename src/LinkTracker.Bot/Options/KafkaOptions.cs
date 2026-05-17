using LinkTracker.Messaging.Contracts;

namespace LinkTracker.Bot.Options;

public record KafkaOptions
{
    public string BootstrapServers { get; init; } = KafkaDefaults.BootstrapServers;
    public string GroupId { get; init; } = KafkaConsumerGroups.Bot;
    public string TopicName { get; init; } = KafkaTopicNames.ProcessedUpdates;
    public string DlqTopicName { get; init; } = KafkaTopicNames.ProcessedUpdatesDlq;
    public int MaxRetryCount { get; init; } = 3;
    public string? SchemaRegistryUrl { get; init; } = KafkaDefaults.SchemaRegistryUrl;
}
