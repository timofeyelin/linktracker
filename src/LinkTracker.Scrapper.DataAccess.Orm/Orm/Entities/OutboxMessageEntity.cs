namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class OutboxMessageEntity
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = null!;
    public string Payload { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
}
