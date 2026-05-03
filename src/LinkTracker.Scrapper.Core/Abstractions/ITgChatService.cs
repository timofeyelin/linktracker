namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ITgChatService
{
    Task<bool> RegisterChatAsync(long chatId, CancellationToken cancellationToken);
    Task<bool> DeleteChatAsync(long chatId, CancellationToken cancellationToken);
    Task<bool> CheckChatExistsAsync(long chatId, CancellationToken cancellationToken);
}
