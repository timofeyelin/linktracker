namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ITgChatService
{
    Task<bool> RegisterChatAsync(long tgChatId, CancellationToken cancellationToken);
    Task<bool> DeleteChatAsync(long tgChatId, CancellationToken cancellationToken);
    Task<bool> CheckChatExistsAsync(long tgChatId, CancellationToken cancellationToken);
}