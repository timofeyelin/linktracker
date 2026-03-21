namespace LinkTracker.Scrapper.Core.DTOs;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}