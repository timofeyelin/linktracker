using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Core.DTO;

public record LinkUpdate
{
    public const string SystemAuthor = "system";

    public long Id { get; init; }
    public required string Url { get; init; }
    public required string Description { get; init; }
    public string Author { get; init; } = SystemAuthor;
    public Guid? EventId { get; init; }

    [JsonPropertyName("tgChatIds")]
    public long[] ChatIds { get; init; } = [];
}
