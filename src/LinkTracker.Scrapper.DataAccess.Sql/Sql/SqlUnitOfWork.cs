using LinkTracker.Scrapper.Core.Abstractions;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public class SqlUnitOfWork(ISqlTransactionContext transactionContext, ILinkRepository links, IOutboxRepository outboxes) : IUnitOfWork
{
    public ILinkRepository Links { get; } = links;
    public IOutboxRepository Outboxes { get; } = outboxes;

    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        await transactionContext.BeginAsync(cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await transactionContext.CommitAsync(cancellationToken);
    }

    public void Dispose()
    {
    }
}