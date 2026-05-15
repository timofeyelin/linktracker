namespace LinkTracker.Bot.DTO;

public record AddLinkRequest
{
    public required string Link { get; init; }
    public string[] Tags { get; init; } = [];
    public string[] Filters { get; init; } = [];
}
