using LinkTracker.Scrapper.Domain;

namespace LinkTracker.Scrapper.Abstractions;

public interface ILinkRepository
{
    Task<TrackedLink?> AddAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken);
    Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllLinksAsync(CancellationToken cancellationToken);
    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);
}