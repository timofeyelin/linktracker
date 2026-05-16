using Confluent.Kafka;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Abstractions;

public interface IProcessedUpdateProducer
{
    Task SendAsync(ProcessedLinkUpdateEvent update, Headers? originalHeaders, CancellationToken cancellationToken);
}
