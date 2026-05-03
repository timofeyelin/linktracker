namespace LinkTracker.Scrapper.Core.DTO;

public record ListLinksResponse
{
    public List<LinkResponse> Links { get; set; } = [];
    public int Size { get; set; }
}
