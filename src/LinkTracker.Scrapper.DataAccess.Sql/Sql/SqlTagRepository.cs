using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlTagRepository(NpgsqlDataSource dataSource, ILogger<SqlTagRepository> logger) : ITagRepository
{
    public async Task<List<string>> GetAllByChatIdAsync(long chatId, int limit, int offset, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT name 
                           FROM tags 
                           WHERE chat_id = @ChatId
                           ORDER BY id
                           LIMIT @Limit OFFSET @Offset;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var tags = await connection.QueryAsync<string>(
            new CommandDefinition(
                sql,
                new { ChatId = chatId, Limit = limit, Offset = offset },
                cancellationToken: cancellationToken
            )
        );

        return tags.ToList();
    }

    public async Task AddAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        const string sql = """
                           INSERT INTO tags (chat_id, name)
                           VALUES (@ChatId, @Name);
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        try
        {
            await connection.ExecuteAsync(new CommandDefinition(sql, new { ChatId = chatId, Name = tagName }, cancellationToken: cancellationToken));
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            logger.LogDebug("Конфликт уникальности (23505): тег {TagName} для чата {ChatId} уже существует в БД", tagName, chatId);
            throw new TagAlreadyExistsException($"Тег '{tagName}' уже существует.");
        }
    }

    public async Task RemoveAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        const string sql = """
                           DELETE FROM tags 
                           WHERE chat_id = @ChatId AND lower(name) = lower(@Name);
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(new CommandDefinition(sql, new { ChatId = chatId, Name = tagName }, cancellationToken: cancellationToken));

        if (rowsAffected == 0)
        {
            logger.LogDebug("SQL Delete не затронул ни одной строки: тег {TagName} чата {ChatId} не найден", tagName, chatId);
            throw new TagNotFoundException($"Тег '{tagName}' не найден.");
        }
    }

    public async Task UpdateAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken)
    {
        const string sql = """
                           UPDATE tags 
                           SET name = @NewName
                           WHERE chat_id = @ChatId AND lower(name) = lower(@OldName);
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        int rowsAffected;
        try
        {
            rowsAffected = await connection.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new { ChatId = chatId, OldName = oldName, NewName = newName },
                    cancellationToken: cancellationToken
                )
            );
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            logger.LogDebug("Конфликт уникальности (23505) при обновлении: тег {NewName} для чата {ChatId} уже существует", newName, chatId);
            throw new TagAlreadyExistsException($"Тег '{newName}' уже существует.");
        }

        if (rowsAffected == 0)
        {
            logger.LogDebug("SQL Update не затронул ни одной строки: исходный тег {OldName} чата {ChatId} не найден", oldName, chatId);
            throw new TagNotFoundException($"Тег '{oldName}' не найден.");
        }
    }
}