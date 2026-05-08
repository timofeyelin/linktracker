namespace LinkTracker.Scrapper.Options;

public sealed class IpRateLimitingOptions
{
    public int PermitLimit { get; init; } = 60;
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
    public int QueueLimit { get; init; } = 0;
}
