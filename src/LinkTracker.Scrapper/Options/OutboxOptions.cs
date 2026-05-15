namespace LinkTracker.Scrapper.Options;

public sealed class OutboxOptions
{
    public int BatchSize { get; init; } = 50;
    public int MaxAttempts { get; init; } = 10;
    public TimeSpan LockTtl { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(2);
}
