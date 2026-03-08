namespace LinkTracker.Bot.Configuration;

public record ScrapperClientOptions
{
    public required string BaseAddress { get; init; }
}