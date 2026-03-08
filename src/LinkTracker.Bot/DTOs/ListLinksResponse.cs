namespace LinkTracker.Bot.DTOs;

public record ListLinksResponse
{
    public List<LinkResponse> Links { get; init; } = [];
    public int Size { get; init; }
}