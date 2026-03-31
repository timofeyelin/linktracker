namespace LinkTracker.Scrapper.DTO;

public record ListLinksResponse
{
    public List<LinkResponse> Links { get; set; } = new();
    public int Size { get; set; }
}