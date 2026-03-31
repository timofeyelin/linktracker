namespace LinkTracker.Scrapper.DTO;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}