namespace LinkTracker.Scrapper.Core.DTO;

public record AddLinkRequest
{
    public required string Link { get; init; }
    public List<string> Tags { get; init; } = [];
    public List<string> Filters { get; init; } = [];
}
