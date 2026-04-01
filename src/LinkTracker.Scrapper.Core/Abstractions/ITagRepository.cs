namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ITagRepository
{
    Task<List<string>> GetAllByChatIdAsync(long chatId, CancellationToken cancellationToken);
    Task AddAsync(long chatId, string tagName, CancellationToken cancellationToken);
    Task RemoveAsync(long chatId, string tagName, CancellationToken cancellationToken);
    Task UpdateAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken);
}