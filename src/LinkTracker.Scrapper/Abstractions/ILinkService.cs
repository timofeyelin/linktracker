using LinkTracker.Scrapper.Domain;

namespace LinkTracker.Scrapper.Abstractions;

public interface ILinkService
{
    Task<TrackedLink?> AddLinkAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken);
    Task<TrackedLink?> RemoveLinkAsync(long tgChatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetLinksAsync(long tgChatId, string[]? tags, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllLinksAsync(CancellationToken cancellationToken);
    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);
    Task<bool> CheckLinkExistsAsync(long tgChatId, string url, CancellationToken ct);
}