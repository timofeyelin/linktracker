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
            Error = message.Error
        };

        dbContext.OutboxMessages.Add(entity);
        return Task.CompletedTask;
    }

    public async Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("GetUnprocessedMessagesAsync должен вызываться внутри транзакции UnitOfWork!");
        }

        var entities = await dbContext.OutboxMessages
            .FromSql($"""
                      SELECT * FROM outbox_messages 
                      WHERE processed_at IS NULL AND error_text IS NULL 
                      ORDER BY created_at 
                      LIMIT {batchSize} 
                      FOR UPDATE SKIP LOCKED
                      """)
            .ToListAsync(cancellationToken);

        return entities.Select(e => new OutboxMessage
        {
            Id = e.Id,
            EventType = Enum.Parse<OutboxEventType>(e.EventType, true),
            Payload = e.Payload,
            CreatedAt = e.CreatedAt,
            ProcessedAt = e.ProcessedAt,
            Error = e.Error
        }).ToList();
    }

    public async Task MarkAsProcessedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.OutboxMessages
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.ProcessedAt, DateTimeOffset.UtcNow),
                cancellationToken);
    }

    public async Task MarkAsFailedAsync(Guid id, string error, CancellationToken cancellationToken = default)
    {
        await dbContext.OutboxMessages
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Error, error),
                cancellationToken);
    }
}