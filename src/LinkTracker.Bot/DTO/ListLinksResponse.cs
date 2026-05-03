namespace LinkTracker.Bot.DTO;

public record ListLinksResponse
{
    public List<LinkResponse> Links { get; init; } = [];
    public int Size { get; init; }
}
