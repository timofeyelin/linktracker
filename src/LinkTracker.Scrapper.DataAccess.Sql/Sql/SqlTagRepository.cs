using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlTagRepository(IConfiguration configuration) : ITagRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
                                                ?? throw new InvalidOperationException("Connection string is missing");

    public async Task<List<string>> GetAllByChatIdAsync(long chatId, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT name 
                           FROM tags 
                           WHERE chat_id = @ChatId;
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);
        var tags = await connection.QueryAsync<string>(
            new CommandDefinition(sql, new { ChatId = chatId }, cancellationToken: cancellationToken)
        );

        return tags.ToList();
    }

    public async Task AddAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        const string sql = """
                           INSERT INTO tags (chat_id, name)
                           VALUES (@ChatId, @Name)
                           ON CONFLICT (chat_id, lower(name)) DO NOTHING;
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.ExecuteAsync(
            new CommandDefinition(sql, new { ChatId = chatId, Name = tagName }, cancellationToken: cancellationToken)
        );
    }

    public async Task RemoveAsync(long chatId, string tagName, CancellationToken cancellationToken)
    {
        const string sql = """
                           DELETE FROM tags 
                           WHERE chat_id = @ChatId AND lower(name) = lower(@Name);
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.ExecuteAsync(
            new CommandDefinition(sql, new { ChatId = chatId, Name = tagName }, cancellationToken: cancellationToken)
        );
    }

    public async Task UpdateAsync(long chatId, string oldName, string newName, CancellationToken cancellationToken)
    {
        const string sql = """
                           UPDATE tags 
                           SET name = @NewName
                           WHERE chat_id = @ChatId AND lower(name) = lower(@OldName);
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);

        try
        {
            await connection.ExecuteAsync(
                new CommandDefinition(sql, new { ChatId = chatId, OldName = oldName, NewName = newName }, cancellationToken: cancellationToken)
            );
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            throw new TagAlreadyExistsException($"Тег с именем '{newName}' уже существует у этого пользователя.");
        }
    }
}