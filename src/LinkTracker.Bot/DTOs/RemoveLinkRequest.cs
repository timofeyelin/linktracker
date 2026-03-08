namespace LinkTracker.Bot.DTOs;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}