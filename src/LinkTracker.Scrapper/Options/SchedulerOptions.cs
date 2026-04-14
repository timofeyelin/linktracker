using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Options;

public record SchedulerOptions
{
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(10);

    [Range(50, 500)]
    public int BatchSize { get; init; } = 50;
}
