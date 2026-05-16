using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Models;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class UpdateFilter : IUpdateFilter
{
    private readonly HashSet<string> _excludedAuthors;
    private readonly FilteringOptions _options;
    private readonly string[] _stopWords;

    public UpdateFilter(IOptions<AiAgentOptions> options)
    {
        _options = options.Value.Filtering;
        _stopWords = _options.StopWords.Where(word => !string.IsNullOrWhiteSpace(word)).Select(word => word.Trim()).ToArray();
        _excludedAuthors = _options.ExcludedAuthors.Where(author => !string.IsNullOrWhiteSpace(author)).Select(author => author.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public FilterResult Check(RawLinkUpdateEvent update)
    {
        if (_excludedAuthors.Contains(update.Author.Trim()))
        {
            return FilterResult.Rejected($"автор '{update.Author}' находится в списке исключений");
        }

        if (update.Description.Trim().Length < _options.MinLength)
        {
            return FilterResult.Rejected($"длина текста меньше минимальной: {update.Description.Trim().Length} < {_options.MinLength}");
        }

        var stopWord = _stopWords.FirstOrDefault(word => update.Description.Contains(word, StringComparison.OrdinalIgnoreCase));
        if (stopWord != null)
        {
            return FilterResult.Rejected($"текст содержит стоп-слово '{stopWord}'");
        }

        return FilterResult.Allowed;
    }
}
