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


}