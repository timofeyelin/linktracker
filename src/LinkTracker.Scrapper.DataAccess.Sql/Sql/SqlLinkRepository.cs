using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlLinkRepository(IConfiguration configuration) : ILinkRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string is missing");

    public async Task<TrackedLink?> AddAsync(long chatId, string url, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        tags ??= [];
        filters ??= [];
        var source =
            url.Contains("github.com") ? "github"
            : url.Contains("stackoverflow.com") ? "stackoverflow"
            : "other";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            const string linkSql = """
                                   INSERT INTO links (url, source)
                                   VALUES (@Url, @Source)
                                   ON CONFLICT (url) DO UPDATE SET url = EXCLUDED.url
                                   RETURNING 
                                       id, 
                                       url, 
                                       last_observed_update_at AS last_updated_at;
                                   """;
            var link = await connection.QuerySingleAsync<TrackedLink>(new CommandDefinition(linkSql, new { Url = url, Source = source }, transaction, cancellationToken: cancellationToken));
            link.ChatId = chatId;
            const string subSql = """
                                  INSERT INTO subscriptions (chat_id, link_id, filters)
                                  VALUES (@ChatId, @LinkId, @Filters)
                                  RETURNING id;
                                  """;
            var subId = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    subSql,
                    new { ChatId = chatId, LinkId = link.Id, Filters = filters.ToArray() },
                    transaction,
                    cancellationToken: cancellationToken
                )
            );

            if (tags.Any())
            {
                const string insertTagsSql = """
                                             INSERT INTO tags (chat_id, name)
                                             SELECT @ChatId, unnest(@Tags::text[])
                                             ON CONFLICT (chat_id, lower(name)) DO NOTHING; 
                                             """;
                await connection.ExecuteAsync(new CommandDefinition(insertTagsSql, new { ChatId = chatId, Tags = tags.ToArray() }, transaction, cancellationToken: cancellationToken));

                const string linkTagsSql = """
                                           INSERT INTO subscription_tags (subscription_id, tag_id, chat_id)
                                           SELECT @SubId, t.id, @ChatId
                                           FROM tags t
                                           WHERE t.chat_id = @ChatId AND lower(t.name) = ANY(SELECT lower(unnest(@Tags::text[])));
                                           """;
                await connection.ExecuteAsync(
                    new CommandDefinition(
                        linkTagsSql,
                        new { SubId = subId, ChatId = chatId, Tags = tags.ToArray() },
                        transaction,
                        cancellationToken: cancellationToken
                    )
                );
            }

            await transaction.CommitAsync(cancellationToken);
            return link;
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            await transaction.RollbackAsync(cancellationToken);

            throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TrackedLink?> RemoveAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        var sql = """
                  WITH deleted_sub AS (
                      DELETE FROM subscriptions
                      WHERE chat_id = @ChatId AND link_id = (SELECT id FROM links WHERE url = @Url)
                      RETURNING link_id, chat_id
                  )
                  SELECT 
                      l.id, 
                      d.chat_id,
                      l.url, 
                      l.last_observed_update_at AS last_updated_at
                  FROM links l
                  JOIN deleted_sub d ON l.id = d.link_id;
                  """;

        await using var connection = new NpgsqlConnection(_connectionString);

        return await connection.QuerySingleOrDefaultAsync<TrackedLink>(new CommandDefinition(sql, new { ChatId = chatId, Url = url }, cancellationToken: cancellationToken));
    }

    public async Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        var hasTags = tags is { Length: > 0 };

        var sql = """
                  SELECT 
                      l.id, 
                      s.chat_id, 
                      l.url, 
                      l.last_observed_update_at AS last_updated_at,
                      ARRAY(
                      SELECT t.name 
                      FROM subscription_tags st
                      JOIN tags t ON st.tag_id = t.id
                      WHERE st.subscription_id = s.id
                  ) AS tags
                  FROM links l
                  JOIN subscriptions s ON l.id = s.link_id
                  WHERE s.chat_id = @ChatId
                  """;

        if (hasTags)
        {
            sql += """
                     AND EXISTS (
                         SELECT 1 
                         FROM subscription_tags st
                         JOIN tags t ON st.tag_id = t.id
                         WHERE st.subscription_id = s.id AND lower(t.name) = ANY(SELECT lower(unnest(@Tags::text[])))
                     )
                   """;
        }

        sql += """

                  ORDER BY l.id
                  LIMIT @Limit OFFSET @Offset;
               """;

        await using var connection = new NpgsqlConnection(_connectionString);
        var links = await connection.QueryAsync<TrackedLink>(new CommandDefinition(
            sql,
            new { ChatId = chatId, Limit = limit, Offset = offset, Tags = tags ?? [] },
            cancellationToken: cancellationToken));

        return links.ToList();
    }

    public async Task<bool> ExistsAsync(long chatId, string url, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT EXISTS (
                               SELECT 1 FROM subscriptions s
                               JOIN links l ON s.link_id = l.id
                               WHERE s.chat_id = @ChatId AND l.url = @Url
                           );
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { ChatId = chatId, Url = url }, cancellationToken: cancellationToken));
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT 
                               l.id,
                               s.chat_id, 
                               l.url, 
                               l.last_observed_update_at AS last_updated_at,
                               ARRAY(
                               SELECT t.name 
                               FROM subscription_tags st
                               JOIN tags t ON st.tag_id = t.id
                               WHERE st.subscription_id = s.id
                           ) AS tags
                           FROM subscriptions s
                           INNER JOIN links l ON s.link_id = l.id
                           ORDER BY l.id, s.id
                           LIMIT @Limit OFFSET @Offset;
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);

        var links = await connection.QueryAsync<TrackedLink>(new CommandDefinition(
            sql,
            new { Limit = limit, Offset = offset },
            cancellationToken: cancellationToken));

        return links.ToList();
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        const string sql = """
                           UPDATE links 
                           SET last_observed_update_at = @NewUpdatedAt,
                               last_checked_at = now()
                           WHERE id = @Id;
                           """;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id, NewUpdatedAt = newUpdatedAt }, cancellationToken: cancellationToken));
    }
}