using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinkRepository
{
    Task<TrackedLink?> AddAsync(long chatId, string url, string source, List<string> tags, List<string> filters, CancellationToken cancellationToken);

    Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken);

    Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken);

    Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken);

    Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken);

    Task UpdateLinkCheckedAtAsync(long id, DateTimeOffset checkedAt, CancellationToken cancellationToken);

    Task UpdateLinksCheckedAtAsync(IReadOnlyCollection<long> ids, DateTimeOffset checkedAt, CancellationToken cancellationToken);

    Task<List<LinkForUpdate>> GetLinksForUpdateAsync(int batchSize, TimeSpan expirationTime, CancellationToken cancellationToken);
}
