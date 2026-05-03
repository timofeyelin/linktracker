namespace LinkTracker.Scrapper.Options;

public record KafkaOptions
{
    public string BootstrapServers { get; init; } = "127.0.0.1:9092,127.0.0.1:9093,127.0.0.1:9094";
    public string TopicName { get; init; } = "link-updates";
    public string? SchemaRegistryUrl { get; init; } = "http://localhost:8082";
}
