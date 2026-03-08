using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.DTOs;

public record StackOverflowQuestion
{
    [JsonPropertyName("question_id")]
    public long QuestionId { get; init; }

    [JsonPropertyName("title")]
    public required string Title { get; init; }

    [JsonPropertyName("last_activity_date")]
    public long LastActivityDate { get; init; }
}