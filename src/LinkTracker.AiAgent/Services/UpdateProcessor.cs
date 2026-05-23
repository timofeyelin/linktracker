using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class UpdateProcessor(
    IUpdateFilter filter,
    IUpdateSummarizer summarizer,
    IUpdatePrioritizer prioritizer,
    IOptions<AiAgentOptions> options,
    ILogger<UpdateProcessor> logger
) : IUpdateProcessor
{
    private readonly int _summarizationThreshold = options.Value.Summarization.Threshold;

    public async Task<ProcessedLinkUpdateEvent?> ProcessAsync(RawLinkUpdateEvent update, CancellationToken cancellationToken)
    {
        var filterResult = filter.Check(update);
        if (!filterResult.IsAllowed)
        {
            logger.LogInformation("Raw update {Id} (event {EventId}) отфильтрован: {Reason}.", update.Id, update.EventId, filterResult.Reason);
            return null;
        }

        var description = update.Description.Trim();
        var priority = prioritizer.DeterminePriority(description);

        if (description.Length > _summarizationThreshold)
        {
            description = await summarizer.SummarizeAsync(description, cancellationToken);
            logger.LogInformation("Raw update {Id} (event {EventId}) суммаризирован. Было символов: {OriginalLength}, стало: {SummaryLength}.", update.Id, update.EventId, update.Description.Length, description.Length);
        }

        return new ProcessedLinkUpdateEvent
        {
            Id = update.Id,
            Url = update.Url,
            Description = description,
            TgChatIds = update.TgChatIds,
            EventId = update.EventId,
            Priority = priority,
        };
    }
}
