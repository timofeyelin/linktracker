namespace LinkTracker.Scrapper.Options;

public record KafkaOptions
{
    public string BootstrapServers{ get; init; } = "localhost:9092,localhost:9093,localhost:9094";
}