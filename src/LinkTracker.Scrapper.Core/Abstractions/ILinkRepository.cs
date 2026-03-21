using LinkTracker.Scrapper.Core.Domain;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinkRepository
{
    Task<TrackedLink?> AddAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken);
    Task<TrackedLink?> RemoveAsync(long tgChatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllByChatIdAsync(long tgChatId, int limit, int offset, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(long tgChatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken);
    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);
}