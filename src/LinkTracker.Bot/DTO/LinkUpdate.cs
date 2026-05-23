using System.Text.Json.Serialization;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.Bot.DTO;

public record LinkUpdate
{
    public long Id { get; init; }
    public required string Url { get; init; }
    public required string Description { get; init; }
    public string Priority { get; init; } = UpdatePriorities.Medium;
    public Guid? EventId { get; init; }

    [JsonPropertyName("tgChatIds")]
    public long[] ChatIds { get; init; } = [];
}
