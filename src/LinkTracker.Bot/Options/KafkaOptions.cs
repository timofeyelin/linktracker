namespace LinkTracker.Bot.Options;

public record KafkaOptions
{
    public string BootstrapServers { get; init; } = "127.0.0.1:9092,127.0.0.1:9093,127.0.0.1:9094";
    public string GroupId { get; init; } = "bot-consumer-group";
    public string TopicName { get; init; } = "link-updates";
    public string DlqTopicName { get; init; } = "link-updates-dlq";
    public int MaxRetryCount { get; init; } = 3;
    public string? SchemaRegistryUrl { get; init; } = "http://localhost:8082";
    public KafkaMessageFormat MessageFormat { get; init; } = KafkaMessageFormat.Json;
}

public enum KafkaMessageFormat
{
    Json,
    Avro,
}
