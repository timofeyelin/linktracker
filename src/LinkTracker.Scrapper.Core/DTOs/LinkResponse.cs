namespace LinkTracker.Scrapper.Core.DTOs;

public record LinkResponse
{
    public long Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public List<string> Filters { get; set; } = new();
}