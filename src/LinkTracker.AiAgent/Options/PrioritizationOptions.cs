namespace LinkTracker.AiAgent.Options;

public sealed class PrioritizationOptions
{
    public string[] HighKeywords { get; init; } = ["critical", "urgent", "breaking", "security"];
    public string[] LowKeywords { get; init; } = ["minor", "typo", "chore", "docs"];
}
