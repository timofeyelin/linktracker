namespace LinkTracker.Bot.DTOs;

public record LinkResponse
{
    public long Id { get; init; }
    public string Url { get; init; } = string.Empty;
    public List<string> Tags { get; init; } = [];
    public List<string> Filters { get; init; } = [];
}