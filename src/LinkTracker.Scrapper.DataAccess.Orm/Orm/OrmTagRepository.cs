using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmTagRepository(AppDbContext dbContext) : ITagRepository
{
    public async Task<List<string>> GetAllByChatIdAsync(long chatId, CancellationToken cancellationToken)
    {
        return await dbContext.Tags.Where(t => t.ChatId == chatId).Select(tag => tag.Name).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Tags
            .AnyAsync(t => t.ChatId == chatId && t.Name.Equals(tagName, StringComparison.CurrentCultureIgnoreCase), cancellationToken);
        if (!exists)
        {
            dbContext.Tags.Add(new TagEntity { ChatId = chatId, Name = tagName });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RemoveAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        await dbContext.Tags
            .Where(t => t.ChatId == chatId && t.Name.ToLower() == tagName.ToLower())
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task UpdateAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken)
    {
        var tag = await dbContext.Tags.FirstOrDefaultAsync(t => t.ChatId == chatId && t.Name.ToLower() == oldName.ToLower(), cancellationToken);

        if (tag == null)
        {
            return;
        }

        tag.Name = newName;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            throw new TagAlreadyExistsException($"Тег с именем '{newName}' уже существует.");
        }
    }
}