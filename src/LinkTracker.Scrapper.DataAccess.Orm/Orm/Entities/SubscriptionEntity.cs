namespace LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;

public class SubscriptionEntity
{
    public long Id { get; set; }
    public long ChatId { get; set; }
    public long LinkId { get; set; }


    public List<string> Filters { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public TgChatEntity Chat { get; set; } = null!;
    public LinkEntity Link { get; set; } = null!;
    public ICollection<SubscriptionTagEntity> SubscriptionTags { get; set; } = new List<SubscriptionTagEntity>();
}