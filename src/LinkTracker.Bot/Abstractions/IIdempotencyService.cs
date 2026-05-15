namespace LinkTracker.Bot.Abstractions;

public interface IIdempotencyService
{
    Task<bool> IsProcessedAsync(string messageId, CancellationToken cancellationToken = default);
    Task MarkAsProcessedAsync(string messageId, CancellationToken cancellationToken = default);
}
