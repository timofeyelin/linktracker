namespace LinkTracker.Messaging.Contracts;

public partial class ProcessedLinkUpdateEvent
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

    public IList<long> TgChatIds
    {
        get => tgChatIds;
        set => tgChatIds = value;
    }

    public string Priority
    {
        get => priority;
        set => priority = value;
    }

    public Guid? EventId
    {
        get => Guid.TryParse(eventId, out var parsedEventId) ? parsedEventId : null;
        set => eventId = value?.ToString();
    }
}
