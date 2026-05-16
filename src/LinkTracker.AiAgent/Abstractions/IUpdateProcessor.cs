using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Abstractions;

public interface IUpdateProcessor
{
    Task<ProcessedLinkUpdateEvent?> ProcessAsync(RawLinkUpdateEvent update, CancellationToken cancellationToken);
}
