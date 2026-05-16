using System.Text.Json.Serialization;

namespace LinkTracker.Messaging.Contracts;

public sealed record RawLinkUpdateEvent
{
    public long Id { get; init; }
    public required string Url { get; init; }
    public required string Description { get; init; }
    public required string Author { get; init; }
    public Guid? EventId { get; init; }

    [JsonPropertyName("tgChatIds")]
    public long[] TgChatIds { get; init; } = [];
}
