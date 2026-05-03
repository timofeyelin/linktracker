namespace LinkTracker.Bot.DTO;

public record RemoveLinkRequest
{
    public string Link { get; init; } = string.Empty;
}
