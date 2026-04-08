using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmTagRepository(AppDbContext dbContext, ILogger<OrmTagRepository> logger) : ITagRepository
{
    public async Task<List<string>> GetAllByChatIdAsync(long chatId, int limit, int offset, CancellationToken cancellationToken)
    {
        logger.LogDebug("Чтение списка тегов из БД. Чат: {ChatId}, Offset: {Offset}, Limit: {Limit}", chatId, offset, limit);

        return await dbContext.Tags
            .Where(t => t.ChatId == chatId)
            .OrderBy(t => t.Id)
            .Skip(offset)
            .Take(limit)
            .Select(tag => tag.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Tags
            .AnyAsync(t => t.ChatId == chatId && t.Name.ToLower() == tagName.ToLower(),
                cancellationToken);

        if (exists)
        {
            logger.LogDebug("Предотвращено добавление дубликата тега {TagName} для чата {ChatId} на уровне проверки перед сохранением", tagName, chatId);
            throw new TagAlreadyExistsException($"Тег '{tagName}' уже существует.");
        }

        logger.LogDebug("Создание новой сущности тега {TagName} в контексте БД для чата {ChatId}", tagName, chatId);
        dbContext.Tags.Add(new TagEntity { ChatId = chatId, Name = tagName });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            logger.LogWarning("Перехвачен технический конфликт уникальности БД (23505) при добавлении тега {TagName} чата {ChatId}", tagName, chatId);
            throw new TagAlreadyExistsException($"Тег '{tagName}' уже существует.");
        }
    }

    public async Task RemoveAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        logger.LogDebug("Выполнение прямого удаления тега {TagName} для чата {ChatId}", tagName, chatId);

        var deleted = await dbContext.Tags
            .Where(t => t.ChatId == chatId && t.Name.ToLower() == tagName.ToLower())
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted == 0)
        {
            logger.LogDebug("Команда удаления тега {TagName} для чата {ChatId} затронула 0 строк", tagName, chatId);
            throw new TagNotFoundException($"Тег '{tagName}' не найден.");
        }

        logger.LogDebug("Тег {TagName} чата {ChatId} физически удален. Затронуто строк: {Count}", tagName, chatId, deleted);
    }

    public async Task UpdateAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken)
    {
        var tag = await dbContext.Tags.FirstOrDefaultAsync(t => t.ChatId == chatId && t.Name.ToLower() == oldName.ToLower(), cancellationToken);

        if (tag == null)
        {
            logger.LogDebug("Запись тега {OldName} для чата {ChatId} не найдена в БД для обновления", oldName, chatId);
            throw new TagNotFoundException($"Тег '{oldName}' не найден.");
        }

        logger.LogDebug("Изменение имени сущности тега с {OldName} на {NewName} для чата {ChatId}", oldName, newName, chatId);
        tag.Name = newName;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            logger.LogWarning("Перехвачен технический конфликт уникальности БД (23505) при переименовании тега в {NewName} для чата {ChatId}", newName, chatId);
            throw new TagAlreadyExistsException($"Тег '{newName}' уже существует.");
        }
    }
}