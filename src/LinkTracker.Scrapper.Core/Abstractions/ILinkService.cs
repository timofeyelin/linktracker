using LinkTracker.Scrapper.Core.Domain;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinkService
{
    Task<TrackedLink?> AddLinkAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken);
    Task<TrackedLink?> RemoveLinkAsync(long tgChatId, string url, CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetLinksAsync(long tgChatId,  int limit, int offset,CancellationToken cancellationToken);
    Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken);
    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);
}