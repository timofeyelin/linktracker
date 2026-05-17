namespace LinkTracker.Messaging.Contracts;

public partial class RawLinkUpdateEvent
{
    public long Id
    {
        get => id;
        set => id = value;
    }

    public string Url
    {
        get => url;
        set => url = value;
    }

    public string Description
    {
        get => description;
        set => description = value;
    }

    public string Author
    {
        get => author;
        set => author = value;
    }

    public IList<long> TgChatIds
    {
        get => tgChatIds;
        set => tgChatIds = value;
    }

    public Guid? EventId
    {
        get => Guid.TryParse(eventId, out var parsedEventId) ? parsedEventId : null;
        set => eventId = value?.ToString();
    }
}
