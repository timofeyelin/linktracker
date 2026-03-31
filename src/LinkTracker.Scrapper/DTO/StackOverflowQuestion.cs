using System.Text.Json.Serialization;

namespace LinkTracker.Scrapper.DTO;

public record StackOverflowQuestion
{
    public long QuestionId { get; init; }
    
    public required string Title { get; init; }
    
    public long LastActivityDate { get; init; }
}
