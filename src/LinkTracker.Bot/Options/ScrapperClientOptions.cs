namespace LinkTracker.Bot.Options;

public record ScrapperClientOptions
{
    public required string BaseAddress { get; init; }
}
