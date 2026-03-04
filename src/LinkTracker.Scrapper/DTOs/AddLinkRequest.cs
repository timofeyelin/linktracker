namespace LinkTracker.Scrapper.DTOs;

public class AddLinkRequest
{
    public string Link { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public List<string> Filters { get; set; } = new();
}