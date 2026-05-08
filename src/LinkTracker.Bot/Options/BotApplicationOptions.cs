namespace LinkTracker.Bot.Options;

public record BotApplicationOptions
{
    public NotificationTransport NotificationType { get; init; } = NotificationTransport.Kafka;
}

public enum NotificationTransport
{
    Kafka,
    HTTP,
    Fallback,
}
