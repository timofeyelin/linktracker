using Npgsql;

namespace LinkTracker.Scrapper.DataAccess.Sql.Sql;

public interface ISqlTransactionContext
{
    NpgsqlConnection? Connection { get; }
    NpgsqlTransaction? Transaction { get; }
    Task BeginAsync(CancellationToken cancellationToken);
    Task CommitAsync(CancellationToken cancellationToken);
}

public class SqlTransactionContext(NpgsqlDataSource dataSource) : ISqlTransactionContext, IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        if (Transaction != null)
        {
            await Transaction.DisposeAsync();
        }

        if (Connection != null)
        {
            await Connection.DisposeAsync();
        }
    }

    public NpgsqlConnection? Connection { get; private set; }
    public NpgsqlTransaction? Transaction { get; private set; }

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        if (Connection == null)
        {
            Connection = await dataSource.OpenConnectionAsync(cancellationToken);
            Transaction = await Connection.BeginTransactionAsync(cancellationToken);
        }
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (Transaction != null)
        {
            await Transaction.CommitAsync(cancellationToken);
            await Transaction.DisposeAsync();
            Transaction = null;
        }

        if (Connection != null)
        {
            await Connection.DisposeAsync();
            Connection = null;
        }
    }
}
