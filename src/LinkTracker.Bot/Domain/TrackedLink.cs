namespace LinkTracker.Bot.Domain;

public class TrackedLink
{
    public long Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public long TelegramId { get; set; }
    public List<string> Tags { get; set; } = [];
    public List<string> Filters { get; set; } = new();
}