using Microsoft.Extensions.Configuration;

namespace LinkTracker.Scrapper.Options;

public record ScrapperOptions
{
    [ConfigurationKeyName("access-type")]
    public DataAccessType AccessType { get; init; } = DataAccessType.SQL;

    public NotificationTransport NotificationType { get; init; } = NotificationTransport.Kafka;
}

public enum DataAccessType
{
    SQL,
    ORM
}

public enum NotificationTransport
{
    Kafka,
    HTTP
}
