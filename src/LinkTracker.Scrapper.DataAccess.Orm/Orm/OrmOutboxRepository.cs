using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.Enums;
using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class OrmOutboxRepository(AppDbContext dbContext) : IOutboxRepository
{
    public Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var entity = new OutboxMessageEntity
        {
            Id = message.Id,
            EventType = message.EventType.ToString(),
            Payload = message.Payload,
            CreatedAt = message.CreatedAt,
            ProcessedAt = message.ProcessedAt,
            LockedUntil = message.LockedUntil,
            FailedAt = message.FailedAt,
            Attempts = message.Attempts,
            Error = message.Error,
        };

        dbContext.OutboxMessages.Add(entity);
        return Task.CompletedTask;
    }

    public async Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int batchSize, int maxAttempts, TimeSpan lockTtl, CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("GetUnprocessedMessagesAsync должен вызываться внутри транзакции UnitOfWork!");
        }

        var entities = await dbContext
            .OutboxMessages.FromSql(
                $"""
                WITH candidates AS (
                    SELECT id
                    FROM outbox_messages
                    WHERE processed_at IS NULL
                      AND failed_at IS NULL
                      AND attempts < {maxAttempts}
                      AND (locked_until IS NULL OR locked_until <= now())
                    ORDER BY created_at
                    LIMIT {batchSize}
                    FOR UPDATE SKIP LOCKED
                )
                UPDATE outbox_messages AS o
                SET locked_until = now() + {lockTtl}
                FROM candidates c
                WHERE o.id = c.id
                RETURNING o.*
                """
            )
            .ToListAsync(cancellationToken);

        return entities
            .Select(e => new OutboxMessage
            {
                Id = e.Id,
                EventType = Enum.Parse<OutboxEventType>(e.EventType, true),
                Payload = e.Payload,
                CreatedAt = e.CreatedAt,
                ProcessedAt = e.ProcessedAt,
                LockedUntil = e.LockedUntil,
                FailedAt = e.FailedAt,
                Attempts = e.Attempts,
                Error = e.Error,
            })
            .ToList();
    }

    public async Task MarkAsProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.OutboxMessages.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.ProcessedAt, DateTimeOffset.UtcNow).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null).SetProperty(p => p.Error, (string?)null), cancellationToken);
    }

    public async Task MarkAsFailedAsync(Guid id, string error, int maxAttempts, CancellationToken cancellationToken = default)
    {
        await dbContext
            .OutboxMessages.Where(x => x.Id == id && x.ProcessedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Attempts, p => p.Attempts + 1).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null).SetProperty(p => p.FailedAt, p => p.Attempts + 1 >= maxAttempts ? DateTimeOffset.UtcNow : p.FailedAt).SetProperty(p => p.Error, error), cancellationToken);
    }
}
