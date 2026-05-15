namespace LinkTracker.Scrapper.Core.Abstractions;

public interface ITagService
{
    Task<List<string>> GetAllTagsAsync(long chatId, int limit, int offset, CancellationToken cancellationToken);
    Task AddTagAsync(long chatId, string tagName, CancellationToken cancellationToken);
    Task RemoveTagAsync(long chatId, string tagName, CancellationToken cancellationToken);
    Task UpdateTagAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken);
}
