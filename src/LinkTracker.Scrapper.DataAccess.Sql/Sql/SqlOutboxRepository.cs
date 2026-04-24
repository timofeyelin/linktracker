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
                           INSERT INTO outbox_messages (id, event_type, payload, created_at, processed_at, error_text)
                           VALUES (@Id, @EventType, @Payload::jsonb, @CreatedAt, @ProcessedAt, @Error);
                           """;

        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(new CommandDefinition(sql, new
            {
                message.Id,
                EventType = message.EventType.ToString(),
                message.Payload,
                message.CreatedAt,
                message.ProcessedAt,
                message.Error
            },
                GetTransaction(),
                cancellationToken: cancellationToken));
        }
        finally
        {
            if (transactionContext.Connection == null)
            {
                await conn.DisposeAsync();
            }
        }
    }

    public async Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        if (transactionContext.Connection == null || transactionContext.Transaction == null)
        {
            throw new InvalidOperationException("Ошибка: GetUnprocessedMessagesAsync обязан выполняться внутри UnitOfWork транзакции. Иначе блокировка SKIP LOCKED будет потеряна.");
        }

        const string sql = """
                           SELECT id AS Id, event_type AS EventTypeStr, payload::text AS Payload, 
                                  created_at AS CreatedAt, processed_at AS ProcessedAt, error_text AS Error
                           FROM outbox_messages
                           WHERE processed_at IS NULL AND error_text IS NULL 
                           ORDER BY created_at
                           LIMIT @BatchSize
                           FOR UPDATE SKIP LOCKED;
                           """;

        var messages = await transactionContext.Connection.QueryAsync<dynamic>(
            new CommandDefinition(
                sql,
                new { BatchSize = batchSize },
                transactionContext.Transaction,
                cancellationToken: cancellationToken
            )
        );

        return messages.Select(m => new OutboxMessage
        {
            Id = m.id,
            EventType = Enum.Parse<OutboxEventType>((string)m.eventtypestr, true),
            Payload = m.payload,
            CreatedAt = m.createdat,
            ProcessedAt = m.processedat,
            Error = m.error
        }).ToList();
    }

    public async Task MarkAsProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        const string sql = """
                           UPDATE outbox_messages
                           SET processed_at = now()
                           WHERE id = @Id;
                           """;

        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(new CommandDefinition(sql, new { Id = id }, GetTransaction(), cancellationToken: cancellationToken));
        }
        finally
        {
            if (transactionContext.Connection == null)
            {
                await conn.DisposeAsync();
            }
        }
    }

    public async Task MarkAsFailedAsync(Guid id, string error, CancellationToken cancellationToken = default)
    {
        const string sql = """
                           UPDATE outbox_messages
                           SET error_text = @Error
                           WHERE id = @Id;
                           """;

        var conn = await GetConnectionAsync(cancellationToken);
        try
        {
            await conn.ExecuteAsync(new CommandDefinition(sql, new { Id = id, Error = error }, GetTransaction(), cancellationToken: cancellationToken));
        }
        finally
        {
            if (transactionContext.Connection == null)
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
}