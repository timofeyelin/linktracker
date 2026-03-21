namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ITagRepository
{
    Task<List<string>> GetAllByChatIdAsync(long tgChatId, CancellationToken cancellationToken);
    Task AddAsync(long tgChatId, string tagName, CancellationToken cancellationToken);
    Task RemoveAsync(long tgChatId, string tagName, CancellationToken cancellationToken);
    Task UpdateAsync(long tgChatId, string oldName, string newName, CancellationToken cancellationToken);
}