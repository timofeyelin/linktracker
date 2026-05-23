namespace LinkTracker.AiAgent.Options;

public sealed class AiAgentOptions
{
    public FilteringOptions Filtering { get; init; } = new();
    public SummarizationOptions Summarization { get; init; } = new();
    public PrioritizationOptions Prioritization { get; init; } = new();
    public GroupingOptions Grouping { get; init; } = new();
}
