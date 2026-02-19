using LinkTracker.Bot.Domain;

namespace LinkTracker.Bot.Abstractions;

public interface IUserRepository
{
    Task AddAsync(AppUser user, CancellationToken cancellationToken);
    Task<AppUser?> GetByTelegramIdAsync(long telegramId, CancellationToken cancellationToken);
}