namespace LinkTracker.Scrapper.Options;

public record SchedulerOptions
{
    public TimeSpan Interval { get; init; }
}