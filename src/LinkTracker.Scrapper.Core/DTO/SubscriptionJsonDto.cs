using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Core.DTO;

public record SubscriptionJsonDto
{
    [JsonPropertyName("chat_id")]
    public long ChatId { get; init; }

    [JsonPropertyName("filters")]
    public List<string> Filters { get; init; } = [];

    [JsonPropertyName("tags")]
    public List<string> Tags { get; init; } = [];
}
