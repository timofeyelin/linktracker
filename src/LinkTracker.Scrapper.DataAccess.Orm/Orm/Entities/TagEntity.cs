namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class TagEntity
{
    public long Id { get; set; }
    public long ChatId { get; set; }
    public string Name { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public TgChatEntity Chat { get; set; } = null!;
    public ICollection<SubscriptionTagEntity> SubscriptionTags { get; set; } = new List<SubscriptionTagEntity>();
}