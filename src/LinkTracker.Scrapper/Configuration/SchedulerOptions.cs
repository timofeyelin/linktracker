namespace LinkTracker.Scrapper.Configuration;

public record SchedulerOptions
{
    public TimeSpan Interval { get; init; }
}