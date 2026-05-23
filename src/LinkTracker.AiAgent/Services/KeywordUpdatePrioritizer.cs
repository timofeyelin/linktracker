using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class KeywordUpdatePrioritizer : IUpdatePrioritizer
{
    private readonly string[] _highKeywords;
    private readonly string[] _lowKeywords;

    public KeywordUpdatePrioritizer(IOptions<AiAgentOptions> options)
    {
        var prioritization = options.Value.Prioritization;
        _highKeywords = Normalize(prioritization.HighKeywords);
        _lowKeywords = Normalize(prioritization.LowKeywords);
    }

    public string DeterminePriority(string text)
    {
        if (ContainsAny(text, _highKeywords))
        {
            return UpdatePriorities.High;
        }

        if (ContainsAny(text, _lowKeywords))
        {
            return UpdatePriorities.Low;
        }

        return UpdatePriorities.Medium;
    }

    private static string[] Normalize(IEnumerable<string> keywords)
    {
        return keywords.Where(keyword => !string.IsNullOrWhiteSpace(keyword)).Select(keyword => keyword.Trim()).ToArray();
    }

    private static bool ContainsAny(string text, IEnumerable<string> keywords)
    {
        return keywords.Any(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }
}
