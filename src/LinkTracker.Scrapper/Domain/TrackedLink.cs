namespace LinkTracker.Scrapper.Domain;

public class TrackedLink
{
    public long Id { get; set; }
    public long TgChatId { get; set; }
    public string Url { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public List<string> Filters { get; set; } = new();
}