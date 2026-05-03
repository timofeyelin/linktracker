namespace LinkTracker.Scrapper.Core.DTO;

public record StackOverflowAnswer
{
    public long AnswerId { get; init; }
    public required StackOverflowOwner Owner { get; init; }
    public long CreationDate { get; init; }
    public string? BodyMarkdown { get; init; }
}
