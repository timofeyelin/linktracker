using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface ILinkRepository
{
    Task AddAsync(TrackedLink link, CancellationToken cancellationToken);
    Task<List<TrackedLink>?> GetByTelegramIdAsync(long telegramId, CancellationToken cancellationToken);
    Task<bool> RemoveAsync(long telegramId, string url, CancellationToken cancellationToken);
    Task<bool> AddAsync(long telegramId, string url, List<string> tags, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(long telegramId, string url, CancellationToken cancellationToken);
}