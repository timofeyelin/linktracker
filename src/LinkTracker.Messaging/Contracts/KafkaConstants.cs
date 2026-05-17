namespace LinkTracker.Messaging.Contracts;

public static class KafkaDefaults
{
    public const string BootstrapServers = "127.0.0.1:9092,127.0.0.1:9093,127.0.0.1:9094";
    public const string SchemaRegistryUrl = "http://localhost:8082";
}

public static class KafkaTopicNames
{
    public const string RawUpdates = "link.raw-updates";
    public const string RawUpdatesDlq = "link.raw-updates-dlq";
    public const string ProcessedUpdates = "link.processed-updates";
    public const string ProcessedUpdatesDlq = "link.processed-updates-dlq";
}

public static class KafkaConsumerGroups
{
    public const string AiAgent = "ai-agent-consumer-group";
    public const string Bot = "bot-consumer-group";
}

public static class KafkaHeaders
{
    public const string EventId = "eventId";
}

public static class KafkaAcks
{
    public const string All = "all";
    public const string AllCode = "-1";
    public const string Leader = "leader";
    public const string LeaderCode = "1";
    public const string None = "none";
    public const string NoneCode = "0";
}
