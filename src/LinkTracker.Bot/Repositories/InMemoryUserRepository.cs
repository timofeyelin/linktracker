using System.Collections.Concurrent;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Repositories;

public class InMemoryUserRepository : IUserRepository
{
    // Ключ - TelegramID, значение - пользователь
    private readonly ConcurrentDictionary<long, AppUser> _users = new();

    public Task AddAsync(AppUser user, CancellationToken cancellationToken)
    {
        _users.AddOrUpdate(user.TelegramId, user, (key, oldValue) => user);
        return Task.CompletedTask;
    }

    public Task<AppUser?> GetByTelegramIdAsync(long telegramId, CancellationToken cancellationToken)
    {
        _users.TryGetValue(telegramId, out var user);
        return Task.FromResult(user);
    }
}