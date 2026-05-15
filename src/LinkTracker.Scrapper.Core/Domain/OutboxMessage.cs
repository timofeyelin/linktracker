using LinkTracker.Scrapper.Core.Enums;

namespace LinkTracker.Scrapper.Core.Domain;

public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required OutboxEventType EventType { get; set; }
    public required string Payload { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
}
