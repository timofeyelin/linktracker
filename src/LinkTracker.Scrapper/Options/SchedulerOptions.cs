using System.ComponentModel.DataAnnotations;

namespace LinkTracker.Scrapper.Options;

public record SchedulerOptions
{
    [Required]
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(10);

    [Range(50, 500)]
    public int BatchSize { get; init; } = 50;

    [Required]
    public TimeSpan ExpirationTime { get; init; } = TimeSpan.FromMinutes(30);

    [Range(1, 128)]
    public int ParallelThreads { get; init; } = 4;
}
