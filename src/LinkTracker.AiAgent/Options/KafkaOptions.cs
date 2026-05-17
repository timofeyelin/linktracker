using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Options;

public sealed class KafkaOptions
{
    public string BootstrapServers { get; init; } = KafkaDefaults.BootstrapServers;
    public string? SchemaRegistryUrl { get; init; } = KafkaDefaults.SchemaRegistryUrl;
    public string GroupId { get; init; } = KafkaConsumerGroups.AiAgent;
    public string RawTopicName { get; init; } = KafkaTopicNames.RawUpdates;
    public string ProcessedTopicName { get; init; } = KafkaTopicNames.ProcessedUpdates;
    public string DlqTopicName { get; init; } = KafkaTopicNames.RawUpdatesDlq;
    public int MaxRetryCount { get; init; } = 3;
    public string Acks { get; init; } = KafkaAcks.All;
    public int MessageSendMaxRetries { get; init; } = 5;
    public bool EnableIdempotence { get; init; } = true;
}
