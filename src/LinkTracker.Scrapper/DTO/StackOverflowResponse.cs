using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.DTO;

public record StackOverflowResponse
{
    public StackOverflowQuestion[] Items { get; init; } = [];
}
