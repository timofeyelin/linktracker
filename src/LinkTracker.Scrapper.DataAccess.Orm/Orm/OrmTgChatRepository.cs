using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmTgChatRepository(AppDbContext dbContext) : ITgChatRepository
{
    public async Task<bool> AddAsync(long chatId, CancellationToken cancellationToken)
    {
        var exists = await dbContext.TgChats.AnyAsync(c => c.ChatId == chatId, cancellationToken);
        if (exists)
        {
            return false;
        }

        var newChat = new TgChatEntity { ChatId = chatId };

        dbContext.TgChats.Add(newChat);

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        var rowsDeleted = await dbContext.TgChats.Where(c => c.ChatId == chatId).ExecuteDeleteAsync(cancellationToken);

        return rowsDeleted > 0;
    }

    public async Task<bool> ExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        return await dbContext.TgChats.AnyAsync(c => c.ChatId == chatId, cancellationToken);
    }
}