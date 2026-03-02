using System.Collections.Concurrent;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Repositories;

public class InMemoryLinkRepository : ILinkRepository
{
    // Ключ - TelegramID (id пользователя), значение - список его ссылок
    private readonly ConcurrentDictionary<long, List<TrackedLink>> _links = new();


    public Task AddAsync(TrackedLink link, CancellationToken cancellationToken)
    {
        _links.AddOrUpdate(link.TelegramId,
            _ => new List<TrackedLink> { link },
            (_, existingList) =>
            {
                existingList.Add(link);
                return existingList;
            });

        return Task.CompletedTask;
    }

    public Task<List<TrackedLink>?> GetByTelegramIdAsync(long telegramId, CancellationToken cancellationToken)
    {
        _links.TryGetValue(telegramId, out var links);
        return Task.FromResult(links);
    }

    public Task<bool> RemoveAsync(long telegramId, string url, CancellationToken cancellationToken)
    {
        if (!_links.TryGetValue(telegramId, out var userLinks))
        {
            return Task.FromResult(false);
        }

        var removedCount = userLinks.RemoveAll(l => l.Url == url);
        return Task.FromResult(removedCount > 0);

    }

    public Task<bool> AddAsync(long telegramId, string url, List<string> tags, CancellationToken cancellationToken)
    {
        var userLinks = _links.GetOrAdd(telegramId, _ => new List<TrackedLink>());
        if (userLinks.Any(l => l.Url == url))
        {
            return Task.FromResult(false);
        }
        userLinks.Add(new TrackedLink
        {
            TelegramId = telegramId,
            Url = url,
            Tags = tags ?? new List<string>()
        });

        return Task.FromResult(true);
    }
    public Task<bool> ExistsAsync(long telegramId, string url, CancellationToken cancellationToken)
    {
        if (_links.TryGetValue(telegramId, out var userLinks))
        {
            return Task.FromResult(userLinks.Any(l => l.Url == url));
        }
        return Task.FromResult(false);
    }
}