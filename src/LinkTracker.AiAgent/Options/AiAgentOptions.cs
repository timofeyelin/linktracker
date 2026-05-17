namespace LinkTracker.AiAgent.Options;

public sealed class AiAgentOptions
{
    public FilteringOptions Filtering { get; init; } = new();
    public SummarizationOptions Summarization { get; init; } = new();
}

public sealed class FilteringOptions
{
    public string[] StopWords { get; init; } = [];
    public string[] ExcludedAuthors { get; init; } = [];
    public int MinLength { get; init; } = 20;
}

public sealed class SummarizationOptions
{
    public const string DefaultModel = "gemini-3.1-flash-lite";

    public int Threshold { get; init; } = 500;
    public string Model { get; init; } = DefaultModel;
    public string? ApiKey { get; init; }
}
