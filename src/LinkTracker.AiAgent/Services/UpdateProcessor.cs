using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class UpdateProcessor(
    IUpdateFilter filter,
    IUpdateSummarizer summarizer,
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
            logger.LogInformation("Raw update {Id} отфильтрован: {Reason}.", update.Id, filterResult.Reason);
            return null;
        }

        var description = update.Description.Trim();
        if (description.Length > _summarizationThreshold)
        {
            description = await summarizer.SummarizeAsync(description, cancellationToken);
            logger.LogInformation("Raw update {Id} суммаризирован. Было символов: {OriginalLength}, стало: {SummaryLength}.", update.Id, update.Description.Length, description.Length);
        }

        return new ProcessedLinkUpdateEvent
        {
            Id = update.Id,
            Url = update.Url,
            Description = description,
            TgChatIds = update.TgChatIds,
            EventId = update.EventId,
            Priority = UpdatePriorities.High,
        };
    }
}
