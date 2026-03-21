namespace LinkTracker.Scrapper.Core.DTOs;

public record ListLinksResponse
{
    public List<LinkResponse> Links { get; set; } = new();
    public int Size { get; set; }
}