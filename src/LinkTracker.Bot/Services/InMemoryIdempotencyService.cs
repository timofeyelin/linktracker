using LinkTracker.Bot.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace LinkTracker.Bot.Services;

public class InMemoryIdempotencyService(IMemoryCache cache) : IIdempotencyService
{
    private readonly TimeSpan _retentionPeriod = TimeSpan.FromHours(24);

    public Task<bool> IsProcessedAsync(string messageId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"processed_msg_{messageId}";
        var isProcessed = cache.TryGetValue(cacheKey, out _);
        return Task.FromResult(isProcessed);
    }

    public Task MarkAsProcessedAsync(string messageId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"processed_msg_{messageId}";
        cache.Set(cacheKey, true, _retentionPeriod);
        return Task.CompletedTask;
    }
}
