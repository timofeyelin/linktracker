namespace LinkTracker.AiAgent.Models;

public sealed record FilterResult(bool IsAllowed, string? Reason)
{
    public static FilterResult Allowed { get; } = new(true, null);

    public static FilterResult Rejected(string reason)
    {
        return new FilterResult(false, reason);
    }
}
