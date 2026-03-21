using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.Core.DTOs;

public record StackOverflowResponse
{
    [JsonPropertyName("items")] public StackOverflowQuestion[] Items { get; init; } = [];
}