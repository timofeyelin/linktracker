using LinkTracker.Scrapper.Core.Domain;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinkRepository
{
    Task<TrackedLink?> AddAsync(long chatId, string url, string source, List<string> tags, List<string> filters, CancellationToken cancellationToken);

    Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken);

    Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken);

    Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken);

    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);
}