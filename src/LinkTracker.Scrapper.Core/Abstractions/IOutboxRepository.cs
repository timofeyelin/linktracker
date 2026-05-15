using LinkTracker.Scrapper.Core.Domain;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IOutboxRepository
{
    Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default);
    Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int batchSize, int maxAttempts, TimeSpan lockTtl, CancellationToken cancellationToken = default);
    Task MarkAsProcessedAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkAsFailedAsync(Guid id, string error, int maxAttempts, CancellationToken cancellationToken = default);
}
