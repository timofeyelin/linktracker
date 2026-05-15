namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class LinkEntity
{
    public long Id { get; set; }
    public string Url { get; set; } = null!;
    public string Source { get; set; } = null!;
    public DateTimeOffset? LastCheckedAt { get; set; }
    public DateTimeOffset? CheckReservedUntil { get; set; }
    public DateTimeOffset LastObservedUpdateAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<SubscriptionEntity> Subscriptions { get; set; } = new List<SubscriptionEntity>();
}
