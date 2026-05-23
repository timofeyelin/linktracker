using Confluent.Kafka;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Abstractions;

public interface IProcessedUpdatePublisher
{
    Task<IReadOnlyCollection<TopicPartitionOffset>> PublishAsync(
        ProcessedLinkUpdateEvent update,
        Headers? originalHeaders,
        TopicPartitionOffset sourceOffset,
        string sourceKey,
        string sourcePayload,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyCollection<TopicPartitionOffset>> FlushDueAsync(CancellationToken cancellationToken);
    Task<IReadOnlyCollection<TopicPartitionOffset>> FlushAsync(CancellationToken cancellationToken);
    IReadOnlyCollection<BufferedRawUpdate> DiscardDue();
}

public sealed record BufferedRawUpdate(string Key, string Payload, Headers? Headers, TopicPartitionOffset SourceOffset);
