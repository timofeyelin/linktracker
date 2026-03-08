namespace LinkTracker.Scrapper.DTOs;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}