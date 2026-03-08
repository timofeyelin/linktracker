using System.Collections.Concurrent;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.Domain;

namespace LinkTracker.Scrapper.Repositories;

public class InMemoryLinkRepository : ILinkRepository
{
    private readonly ConcurrentDictionary<long, List<TrackedLink>> _links = new();

    private long _nextId = 1;

    public Task<TrackedLink?> AddAsync(long tgChatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        var userLinks = _links.GetOrAdd(tgChatId, _ => new List<TrackedLink>());

        if (userLinks.Any(l => l.Url == url))
        {
            return Task.FromResult<TrackedLink?>(null);
        }

        var newLink = new TrackedLink
        {
            Id = Interlocked.Increment(ref _nextId),
            TgChatId = tgChatId,
            Url = url,
            Tags = tags ?? [],
            Filters = filters ?? []
        };

        userLinks.Add(newLink);
        return Task.FromResult<TrackedLink?>(newLink);
    }

    public Task<TrackedLink?> RemoveAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        if (!_links.TryGetValue(tgChatId, out var userLinks))
        {
            return Task.FromResult<TrackedLink?>(null);
        }

        var linkToRemove = userLinks.FirstOrDefault(l => l.Url == url);
        if (linkToRemove != null)
        {
            userLinks.Remove(linkToRemove);
            return Task.FromResult<TrackedLink?>(linkToRemove);
        }

        return Task.FromResult<TrackedLink?>(null);
    }

    public Task<List<TrackedLink>> GetAllByChatIdAsync(long tgChatId, CancellationToken cancellationToken)
    {
        if (_links.TryGetValue(tgChatId, out var userLinks))
        {
            return Task.FromResult(userLinks.ToList());
        }

        return Task.FromResult(new List<TrackedLink>());
    }

    public Task<bool> ExistsAsync(long tgChatId, string url, CancellationToken cancellationToken)
    {
        if (_links.TryGetValue(tgChatId, out var userLinks))
        {
            return Task.FromResult(userLinks.Any(l => l.Url == url));
        }

        return Task.FromResult(false);
    }

    public Task<List<TrackedLink>> GetAllLinksAsync(CancellationToken cancellationToken)
    {
        var allLinks = _links.Values.SelectMany(list => list).ToList();
        return Task.FromResult(allLinks);
    }

    public Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        var link = _links.Values.SelectMany(list => list).FirstOrDefault(l => l.Id == id);

        if (link != null)
        {
            link.LastUpdatedAt = newUpdatedAt;
        }

        return Task.CompletedTask;
    }
}