using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmTgChatRepository(AppDbContext dbContext, ILogger<OrmTgChatRepository> logger) : ITgChatRepository
{
    public async Task<bool> AddAsync(long chatId, CancellationToken cancellationToken)
    {
        if (await dbContext.TgChats.AnyAsync(c => c.ChatId == chatId, cancellationToken))
        {
            return false;
        }

        dbContext.TgChats.Add(new TgChatEntity { ChatId = chatId });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            logger.LogDebug("Чат {ChatId} уже существует в базе (конфликт 23505)", chatId);
            return false;
        }
    }

    public async Task<bool> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        var rowsDeleted = await dbContext.TgChats.Where(c => c.ChatId == chatId).ExecuteDeleteAsync(cancellationToken);

        logger.LogDebug("Удалено строк для чата {ChatId}: {Count}", chatId, rowsDeleted);
        return rowsDeleted > 0;
    }

    public async Task<bool> ExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        return await dbContext.TgChats.AnyAsync(c => c.ChatId == chatId, cancellationToken);
    }
}
