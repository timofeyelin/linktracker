using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlTgChatRepository(NpgsqlDataSource dataSource, ILogger<SqlTgChatRepository> logger) : ITgChatRepository
{
    public async Task<bool> AddAsync(long chatId, CancellationToken cancellationToken)
    {
        const string sql = """
                           INSERT INTO tg_chats (chat_id) 
                           VALUES (@ChatId)
                           ON CONFLICT (chat_id) DO NOTHING;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { ChatId = chatId }, cancellationToken: cancellationToken)
        );

        if (rowsAffected == 0)
        {
            logger.LogDebug("SQL Insert проигнорирован (ON CONFLICT): чат {ChatId} уже существует в БД", chatId);
        }

        return rowsAffected > 0;
    }

    public async Task<bool> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        const string sql = """
                           DELETE FROM tg_chats 
                           WHERE chat_id = @ChatId;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { ChatId = chatId }, cancellationToken: cancellationToken)
        );

        if (rowsAffected == 0)
        {
            logger.LogDebug("SQL Delete не затронул ни одной строки: чат {ChatId} не найден", chatId);
        }

        return rowsAffected > 0;
    }

    public async Task<bool> ExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT EXISTS (
                               SELECT 1 FROM tg_chats WHERE chat_id = @ChatId
                           );
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { ChatId = chatId }, cancellationToken: cancellationToken)
        );
    }
}