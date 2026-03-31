namespace LinkTracker.Bot.DTO;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}