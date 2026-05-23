namespace LinkTracker.AiAgent.Options;

public sealed class SummarizationOptions
{
    public const string DefaultModel = "gemini-3.1-flash-lite";

    public int Threshold { get; init; } = 500;
    public string Model { get; init; } = DefaultModel;
    public string? ApiKey { get; init; }
}
