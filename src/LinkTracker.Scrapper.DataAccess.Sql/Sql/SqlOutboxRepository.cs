using Dapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Enums;
using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlOutboxRepository(NpgsqlDataSource dataSource, ISqlTransactionContext transactionContext) : IOutboxRepository
{
    public async Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO outbox_messages (id, event_type, payload, created_at, processed_at, locked_until, failed_at, attempts, error_text)
            VALUES (@Id, @EventType, @Payload::jsonb, @CreatedAt, @ProcessedAt, @LockedUntil, @FailedAt, @Attempts, @Error);
            """;

        var ownsConnection = transactionContext.Connection == null;
        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new
                    {
                        message.Id,
                        EventType = message.EventType.ToString(),
                        message.Payload,
                        message.CreatedAt,
                        message.ProcessedAt,
                        message.LockedUntil,
                        message.FailedAt,
                        message.Attempts,
                        message.Error,
                    },
                    GetTransaction(),
                    cancellationToken: cancellationToken
                )
            );
        }
        finally
        {
            if (ownsConnection)
            {
                await conn.DisposeAsync();
            }
        }
    }

    public async Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int batchSize, int maxAttempts, TimeSpan lockTtl, CancellationToken cancellationToken = default)
    {
        if (transactionContext.Connection == null || transactionContext.Transaction == null)
        {
            throw new InvalidOperationException("Ошибка: GetUnprocessedMessagesAsync обязан выполняться внутри UnitOfWork транзакции. Иначе блокировка SKIP LOCKED будет потеряна.");
        }

        const string sql = """
            WITH candidates AS (
                SELECT id
                FROM outbox_messages
                WHERE processed_at IS NULL
                    AND failed_at IS NULL
                    AND attempts < @MaxAttempts
                    AND (locked_until IS NULL OR locked_until <= now())
                ORDER BY created_at
                LIMIT @BatchSize
                FOR UPDATE SKIP LOCKED
            )
            UPDATE outbox_messages o
            SET locked_until = now() + @LockTtl
            FROM candidates c
            WHERE o.id = c.id
            RETURNING o.id AS Id, o.event_type AS EventTypeStr, o.payload::text AS Payload,
                      o.created_at AS CreatedAt, o.processed_at AS ProcessedAt,
                      o.locked_until AS LockedUntil, o.failed_at AS FailedAt,
                      o.attempts AS Attempts, o.error_text AS Error;
            """;

        var messages = await transactionContext.Connection.QueryAsync<OutboxMessageRow>(
            new CommandDefinition(
                sql,
                new
                {
                    BatchSize = batchSize,
                    MaxAttempts = maxAttempts,
                    LockTtl = lockTtl,
                },
                transactionContext.Transaction,
                cancellationToken: cancellationToken
            )
        );

        return messages
            .Select(m => new OutboxMessage
            {
                Id = m.Id,
                EventType = Enum.Parse<OutboxEventType>(m.EventTypeStr, true),
                Payload = m.Payload,
                CreatedAt = m.CreatedAt,
                ProcessedAt = m.ProcessedAt,
                LockedUntil = m.LockedUntil,
                FailedAt = m.FailedAt,
                Attempts = m.Attempts,
                Error = m.Error,
            })
            .ToList();
    }

    public async Task MarkAsProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE outbox_messages
            SET processed_at = now(),
                locked_until = NULL,
                error_text = NULL
            WHERE id = @Id;
            """;

        var ownsConnection = transactionContext.Connection == null;
        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(new CommandDefinition(sql, new { Id = id }, GetTransaction(), cancellationToken: cancellationToken));
        }
        finally
        {
            if (ownsConnection)
            {
                await conn.DisposeAsync();
            }
        }
    }

    public async Task MarkAsFailedAsync(Guid id, string error, int maxAttempts, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE outbox_messages
            SET attempts = attempts + 1,
                locked_until = NULL,
                failed_at = CASE WHEN attempts + 1 >= @MaxAttempts THEN now() ELSE failed_at END,
                error_text = @Error
            WHERE id = @Id AND processed_at IS NULL;
            """;

        var ownsConnection = transactionContext.Connection == null;
        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new
                    {
                        Id = id,
                        Error = error,
                        MaxAttempts = maxAttempts,
                    },
                    GetTransaction(),
                    cancellationToken: cancellationToken
                )
            );
        }
        finally
        {
            if (ownsConnection)
            {
                await conn.DisposeAsync();
            }
        }
    }

    private async Task<NpgsqlConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        return transactionContext.Connection ?? await dataSource.OpenConnectionAsync(cancellationToken);
    }

    private NpgsqlTransaction? GetTransaction()
    {
        return transactionContext.Transaction;
    }

    private sealed record OutboxMessageRow
    {
        public Guid Id { get; init; }
        public string EventTypeStr { get; init; } = null!;
        public string Payload { get; init; } = null!;
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset? ProcessedAt { get; init; }
        public DateTimeOffset? LockedUntil { get; init; }
        public DateTimeOffset? FailedAt { get; init; }
        public int Attempts { get; init; }
        public string? Error { get; init; }
    }
}
