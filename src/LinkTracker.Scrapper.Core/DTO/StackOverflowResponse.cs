namespace LinkTracker.Scrapper.Core.DTO;

public record StackOverflowResponse
{
    public StackOverflowQuestion[] Items { get; init; } = [];
}
