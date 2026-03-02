using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface ILinkRepository
{
    Task AddAsync(TrackedLink link, CancellationToken cancellationToken);
    Task<List<TrackedLink>?> GetByTelegramIdAsync(long telegramId, CancellationToken cancellationToken);
    Task<bool> RemoveAsync(long telegramId, string url, CancellationToken cancellationToken);
}