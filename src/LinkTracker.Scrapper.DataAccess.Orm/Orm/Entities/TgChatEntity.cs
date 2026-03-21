namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class TgChatEntity
{
    public long ChatId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<SubscriptionEntity> Subscriptions { get; set; } = new List<SubscriptionEntity>();
    public ICollection<TagEntity> Tags { get; set; } = new List<TagEntity>();
}