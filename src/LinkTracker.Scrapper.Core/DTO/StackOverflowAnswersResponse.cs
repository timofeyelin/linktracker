namespace LinkTracker.Scrapper.Core.DTO;

public record StackOverflowAnswersResponse
{
    public List<StackOverflowAnswer> Items { get; init; } = [];
}
