using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.DTO;

public record StackOverflowResponse
{
    [JsonPropertyName("items")] public StackOverflowQuestion[] Items { get; init; } = [];
}