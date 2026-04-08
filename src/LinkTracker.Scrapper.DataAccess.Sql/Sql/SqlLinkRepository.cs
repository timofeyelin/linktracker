using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Exceptions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlLinkRepository(NpgsqlDataSource dataSource, ILogger<SqlLinkRepository> logger) : ILinkRepository
{
    public async Task<TrackedLink?> AddAsync(long chatId, string url, string source, List<string> tags, List<string> filters, CancellationToken cancellationToken)
    {
        tags ??= [];
        filters ??= [];

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            const string insertSql = """
                                     INSERT INTO links (url, source)
                                     VALUES (@Url, @Source)
                                     ON CONFLICT (url) DO NOTHING;
                                     """;
            await connection.ExecuteAsync(new CommandDefinition(insertSql, new { Url = url, Source = source }, transaction, cancellationToken: cancellationToken));
            const string selectSql = """
                                     SELECT 
                                         id, 
                                         url, 
                                         last_observed_update_at AS last_updated_at
                                     FROM links
                                     WHERE url = @Url;
                                     """;
            var link = await connection.QuerySingleAsync<TrackedLink>(new CommandDefinition(selectSql, new { Url = url }, transaction, cancellationToken: cancellationToken));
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

            link.Tags = tags;
            link.Filters = filters;

            return link;
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            await transaction.RollbackAsync(cancellationToken);

            if (ex.ConstraintName == "subscriptions_chat_id_link_id_key")
            {
                logger.LogDebug("Конфликт уникальности (23505): подписка на {Url} для чата {ChatId} уже существует", url, chatId);
                throw new LinkAlreadyTrackedException($"Вы уже отслеживаете ссылку {url}");
            }

            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Критическая ошибка SQL при добавлении ссылки {Url} для чата {ChatId}. Транзакция отменена", url, chatId);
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
                      RETURNING link_id, chat_id, id AS sub_id, filters 
                  )
                  SELECT 
                      l.id, 
                      d.chat_id,
                      l.url, 
                      d.filters,
                      l.last_observed_update_at AS last_updated_at,
                      ARRAY(
                          SELECT t.name 
                          FROM subscription_tags st
                          JOIN tags t ON st.tag_id = t.id
                          WHERE st.subscription_id = d.sub_id
                      ) AS Tags
                  FROM links l
                  JOIN deleted_sub d ON l.id = d.link_id;
                  """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var dto = await connection.QuerySingleOrDefaultAsync<TrackedLinkDto>(
            new CommandDefinition(sql, new { ChatId = chatId, Url = url }, cancellationToken: cancellationToken)
        );

        if (dto is null)
        {
            logger.LogDebug("SQL Delete не затронул ни одной строки: подписка чата {ChatId} на {Url} не найдена", chatId, url);
            return null;
        }

        return new TrackedLink
        {
            Id = dto.Id,
            ChatId = dto.ChatId,
            Url = dto.Url,
            Filters = dto.Filters?.ToList() ?? [],
            Tags = dto.Tags?.ToList() ?? [],
            LastUpdatedAt = dto.LastUpdatedAt
        };
    }

    public async Task<List<TrackedLink>> GetAllByChatIdAsync(long chatId, string[]? tags, int limit, int offset, CancellationToken cancellationToken)
    {
        var hasTags = tags is { Length: > 0 };

        var sql = """
                  SELECT 
                      l.id, 
                      s.chat_id, 
                      l.url, 
                      s.filters,
                      l.last_observed_update_at AS last_updated_at,
                      ARRAY(
                          SELECT t.name 
                          FROM subscription_tags st
                          JOIN tags t ON st.tag_id = t.id
                          WHERE st.subscription_id = s.id
                      ) AS Tags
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

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var dto = await connection.QueryAsync<TrackedLinkDto>(new CommandDefinition(
            sql,
            new { ChatId = chatId, Limit = limit, Offset = offset, Tags = tags ?? [] },
            cancellationToken: cancellationToken));

        return dto.Select(d => new TrackedLink
        {
            Id = d.Id,
            ChatId = d.ChatId,
            Url = d.Url,
            Filters = d.Filters?.ToList() ?? [],
            Tags = d.Tags?.ToList() ?? [],
            LastUpdatedAt = d.LastUpdatedAt
        }).ToList();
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

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { ChatId = chatId, Url = url }, cancellationToken: cancellationToken));
    }

    public async Task<List<TrackedLink>> GetAllLinksAsync(int limit, int offset, CancellationToken cancellationToken)
    {
        const string sql = """
                           SELECT 
                               l.id,
                               s.chat_id, 
                               l.url, 
                               s.filters,
                               l.last_observed_update_at AS last_updated_at,
                               ARRAY(
                                   SELECT t.name 
                                   FROM subscription_tags st
                                   JOIN tags t ON st.tag_id = t.id
                                   WHERE st.subscription_id = s.id
                               ) AS Tags
                           FROM subscriptions s
                           INNER JOIN links l ON s.link_id = l.id
                           ORDER BY l.id, s.id
                           LIMIT @Limit OFFSET @Offset;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var dto = await connection.QueryAsync<TrackedLinkDto>(new CommandDefinition(
            sql,
            new { Limit = limit, Offset = offset },
            cancellationToken: cancellationToken));

        return dto.Select(d => new TrackedLink
        {
            Id = d.Id,
            ChatId = d.ChatId,
            Url = d.Url,
            Filters = d.Filters?.ToList() ?? [],
            Tags = d.Tags?.ToList() ?? [],
            LastUpdatedAt = d.LastUpdatedAt
        }).ToList();
    }

    public async Task UpdateLinkLastUpdatedAsync(long id, DateTimeOffset newUpdatedAt, CancellationToken cancellationToken)
    {
        const string sql = """
                           UPDATE links 
                           SET last_observed_update_at = @NewUpdatedAt,
                               last_checked_at = now()
                           WHERE id = @Id;
                           """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rowsAffected = await connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id, NewUpdatedAt = newUpdatedAt }, cancellationToken: cancellationToken));

        if (rowsAffected == 0)
        {
            logger.LogWarning("SQL Update проигнорирован: запись ссылки с ID {LinkId} отсутствует", id);
        }
    }

    private record TrackedLinkDto
    {
        public long Id { get; init; }
        public long ChatId { get; init; }
        public string Url { get; init; } = null!;
        public string[] Filters { get; init; } = [];
        public string[] Tags { get; init; } = [];
        public DateTimeOffset LastUpdatedAt { get; init; }
    }
}