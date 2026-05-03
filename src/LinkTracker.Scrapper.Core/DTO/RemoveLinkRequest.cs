namespace LinkTracker.Scrapper.Core.DTO;

public record RemoveLinkRequest
{
    public string Link { get; set; } = string.Empty;
}
