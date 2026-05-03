using LinkTracker.Scrapper.Core.Abstractions;
using Microsoft.EntityFrameworkCore.Storage;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class EfUnitOfWork(AppDbContext dbContext, ILinkRepository links, IOutboxRepository outboxes) : IUnitOfWork
{
    private IDbContextTransaction? _transaction;

    public ILinkRepository Links { get; } = links;
    public IOutboxRepository Outboxes { get; } = outboxes;

    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        _transaction ??= await dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction == null)
        {
            throw new InvalidOperationException("Транзакция должна быть запущена до вызова репозиториев, чтобы обеспечить согласованность с ExecuteUpdateAsync. Используйте BeginTransactionAsync() явно.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await _transaction.CommitAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public void Dispose()
    {
        _transaction?.Dispose();
    }
}
