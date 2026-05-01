using LinkTracker.Scrapper.Core.DTO;

namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ILinksCacheService
{
    Task<ListLinksResponse> GetOrCreateAsync(
        long chatId,
        string[]? tags,
        int limit,
        int offset,
        Func<Task<ListLinksResponse>> factory,
        CancellationToken cancellationToken = default);

    Task InvalidateAsync(long chatId, CancellationToken cancellationToken = default);
}