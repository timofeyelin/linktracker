using LinkTracker.Scrapper.Core.Abstractions;

namespace LinkTracker.Scrapper.Services;

public class TagService(ITagRepository tagRepository, ILogger<TagService> logger) : ITagService
{
    public async Task<List<string>> GetAllTagsAsync(long chatId, int limit, int offset, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос списка тегов для чата {ChatId}. Параметры пагинации: Limit={Limit}, Offset={Offset}", chatId, limit, offset);

        var tags = await tagRepository.GetAllByChatIdAsync(chatId, limit, offset, cancellationToken);

        logger.LogDebug("Для чата {ChatId} успешно получено {Count} тегов", chatId, tags.Count);
        return tags;
    }

    public async Task AddTagAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        logger.LogDebug("Начато добавление тега {TagName} для чата {ChatId}", tagName.Trim(), chatId);

        await tagRepository.AddAsync(chatId, tagName.Trim(), cancellationToken);

        logger.LogDebug("Тег {TagName} успешно зафиксирован в базе данных для чата {ChatId}", tagName.Trim(), chatId);
    }

    public async Task RemoveTagAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос на удаление тега {TagName} для чата {ChatId}", tagName.Trim(), chatId);

        await tagRepository.RemoveAsync(chatId, tagName.Trim(), cancellationToken);

        logger.LogDebug("Тег {TagName} успешно удален из базы данных для чата {ChatId}", tagName.Trim(), chatId);
    }

    public async Task UpdateTagAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос на переименование тега для чата {ChatId}. Старое имя: {OldName}, новое имя: {NewName}",
            chatId, oldName.Trim(), newName.Trim());

        await tagRepository.UpdateAsync(chatId, oldName.Trim(), newName.Trim(), cancellationToken);

        logger.LogDebug("Тег {OldName} успешно обновлен на {NewName} для чата {ChatId}",
            oldName.Trim(), newName.Trim(), chatId);
    }
}