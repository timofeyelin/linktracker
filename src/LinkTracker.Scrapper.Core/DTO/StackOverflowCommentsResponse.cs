namespace LinkTracker.Scrapper.Core.DTO;

public record StackOverflowCommentsResponse
{
    public IReadOnlyList<StackOverflowComment> Items { get; init; } = [];
}
