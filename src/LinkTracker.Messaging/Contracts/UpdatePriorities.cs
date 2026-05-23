namespace LinkTracker.Messaging.Contracts;

public static class UpdatePriorities
{
    private const int UnknownPriorityRank = 0;
    private const int LowPriorityRank = 1;
    private const int MediumPriorityRank = 2;
    private const int HighPriorityRank = 3;

    public const string High = "HIGH";
    public const string Medium = "MEDIUM";
    public const string Low = "LOW";

    public static int GetRank(string? priority)
    {
        return priority switch
        {
            High => HighPriorityRank,
            Medium => MediumPriorityRank,
            Low => LowPriorityRank,
            _ => UnknownPriorityRank,
        };
    }

    public static string Max(IEnumerable<string> priorities)
    {
        return priorities.OrderByDescending(GetRank).FirstOrDefault() ?? Medium;
    }
}
