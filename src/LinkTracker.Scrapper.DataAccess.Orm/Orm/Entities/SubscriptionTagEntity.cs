namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class SubscriptionTagEntity
{
    public long SubscriptionId { get; set; }
    public long TagId { get; set; }
    public long ChatId { get; set; }

    public SubscriptionEntity Subscription { get; set; } = null!;
    public TagEntity Tag { get; set; } = null!;
}
