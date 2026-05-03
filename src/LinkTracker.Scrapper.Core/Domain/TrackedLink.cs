namespace LinkTracker.Scrapper.Core.Domain;

public class TrackedLink
{
    public long Id { get; set; }
    public long ChatId { get; set; }
    public string Url { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public List<string> Filters { get; set; } = [];
    public DateTimeOffset? LastUpdatedAt { get; set; }
    public DateTimeOffset? LastCheckedAt { get; set; }
}
