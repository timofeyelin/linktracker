using System.Collections.Concurrent;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;

namespace LinkTracker.Scrapper.Repositories;

public class InMemoryLinkRepository : ILinkRepository
{
    private readonly ConcurrentDictionary<LinkKey, TrackedLink> _links = new();
    private long _nextId;

    public Task<TrackedLink?> AddAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        var key = new LinkKey(chatId, url);

        var newId = Interlocked.Increment(ref _nextId);

        var newLink = new TrackedLink
        {
            Id = newId,
            ChatId = chatId,
            Url = url,
            Tags = tags?.ToList() ?? [],
            Filters = filters?.ToList() ?? []
        };

        return _links.TryAdd(key, newLink)
            ? Task.FromResult<TrackedLink?>(Clone(newLink))
            : Task.FromResult<TrackedLink?>(null);
    }

    public Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        var key = new LinkKey(chatId, url);

        if (_links.TryRemove(key, out var removedLink))
        {
            return Task.FromResult<TrackedLink?>(Clone(removedLink));
        }

        return Task.FromResult<TrackedLink?>(null);
    }

    public Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        var query = _links.Values.Where(l => l.ChatId == chatId);

        if (tags is { Length: > 0 })
        {
            query = query.Where(l => l.Tags.Intersect(tags, StringComparer.OrdinalIgnoreCase).Any());
        }

        var userLinks = query
            .Skip(offset)
            .Take(limit)
            .Select(Clone)
            .ToList();

        return Task.FromResult(userLinks);
    }

    public Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        var key = new LinkKey(chatId, url);
        return Task.FromResult(_links.ContainsKey(key));
    }

    public Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        var allLinks = _links.Values
            .Skip(offset)
            .Take(limit)
            .Select(Clone)
            .ToList();

        return Task.FromResult(allLinks);
    }

    public Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        var linkKvp = _links.FirstOrDefault(kvp => kvp.Value.Id == id);

        if (linkKvp.Key == null)
        {
            return Task.CompletedTask;
        }

        while (true)
        {
            if (!_links.TryGetValue(linkKvp.Key, out var currentLink))
            {
                break;
            }

            var updatedLink = Clone(currentLink);
            updatedLink.LastUpdatedAt = newUpdatedAt;

            if (_links.TryUpdate(linkKvp.Key, updatedLink, currentLink))
            {
                break;
            }
        }

        return Task.CompletedTask;
    }

    private static TrackedLink Clone(TrackedLink source)
    {
        return new TrackedLink
        {
            Id = source.Id,
            ChatId = source.ChatId,
            Url = source.Url,
            LastUpdatedAt = source.LastUpdatedAt,
            Tags = source.Tags?.ToList() ?? [],
            Filters = source.Filters?.ToList() ?? []
        };
    }

    private record LinkKey(long ChatId, string Url);
}