namespace LinkTracker.Scrapper.Core.DTO;

public record LinkForUpdate
{
    public long Id { get; init; }
    public string Url { get; init; } = null!;
    public DateTimeOffset? LastUpdatedAt { get; init; }
    public DateTimeOffset? LastCheckedAt { get; init; }
    public IReadOnlyList<SubscriptionJsonDto> Subscriptions { get; init; } = [];
}
