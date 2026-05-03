namespace LinkTracker.Scrapper.Core.DTO;

public record StackOverflowComment
{
    public long CommentId { get; init; }
    public long CreationDate { get; init; }
    public required StackOverflowOwner Owner { get; init; }
    public string? BodyMarkdown { get; init; }
}
