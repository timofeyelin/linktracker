namespace LinkTracker.Scrapper.Abstractions;

public interface ITgChatRepository
{
    Task<bool> AddAsync(long chatId, CancellationToken cancellationToken);
    Task<bool> RemoveAsync(long chatId, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(long chatId, CancellationToken cancellationToken);
}