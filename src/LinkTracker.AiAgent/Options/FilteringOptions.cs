namespace LinkTracker.AiAgent.Options;

public sealed class FilteringOptions
{
    public string[] StopWords { get; init; } = [];
    public string[] ExcludedAuthors { get; init; } = [];
    public int MinLength { get; init; } = 20;
}
