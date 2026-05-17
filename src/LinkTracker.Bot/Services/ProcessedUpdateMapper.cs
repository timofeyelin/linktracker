using LinkTracker.Bot.DTO;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.Bot.Services;

public static class ProcessedUpdateMapper
{
    public static LinkUpdate? Map(ProcessedLinkUpdateEvent? update)
    {
        if (update == null)
        {
            return null;
        }

        return new LinkUpdate
        {
            Id = update.Id,
            Url = update.Url,
            Description = update.Description,
            Priority = update.Priority,
            EventId = update.EventId,
            ChatIds = update.TgChatIds.ToArray(),
        };
    }
}
