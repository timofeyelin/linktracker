namespace LinkTracker.Scrapper.Options;

public sealed class ValkeyOptions
{
    public bool Enabled { get; init; }

    public string Configuration { get; init; } = string.Empty;

    public TimeSpan Ttl { get; init; } = TimeSpan.FromMinutes(5);

    public bool ClientSideCachingEnabled { get; init; }

    public int ClientSideCachingCapacity { get; init; } = 10_000;
}
