using System.Text.Json.Serialization;

namespace LinkTracker.Messaging.Contracts;

public sealed record ProcessedLinkUpdateEvent
{
    public long Id { get; init; }
    public required string Url { get; init; }
    public required string Description { get; init; }
    public string Priority { get; init; } = UpdatePriorities.High;
    public Guid? EventId { get; init; }

    [JsonPropertyName("tgChatIds")]
    public long[] TgChatIds { get; init; } = [];
}
