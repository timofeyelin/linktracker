namespace LinkTracker.AiAgent.Options;

public sealed class KafkaOptions
{
    public string BootstrapServers { get; init; } = "127.0.0.1:9092,127.0.0.1:9093,127.0.0.1:9094";
    public string GroupId { get; init; } = "ai-agent-consumer-group";
    public string RawTopicName { get; init; } = "link.raw-updates";
    public string ProcessedTopicName { get; init; } = "link.processed-updates";
    public string DlqTopicName { get; init; } = "link.raw-updates-dlq";
    public int MaxRetryCount { get; init; } = 3;
    public string Acks { get; init; } = "all";
    public int MessageSendMaxRetries { get; init; } = 5;
    public bool EnableIdempotence { get; init; } = true;
}
