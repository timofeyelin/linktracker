using Confluent.Kafka;

namespace LinkTracker.AiAgent.Abstractions;

public interface IDeadLetterProducer
{
    Task SendAsync(string key, string payload, Headers? originalHeaders, string reason, string? errorMessage, CancellationToken cancellationToken);
}
