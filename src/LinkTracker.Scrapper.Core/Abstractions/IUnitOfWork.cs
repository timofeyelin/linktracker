namespace LinkTracker.Scrapper.Core.Abstractions;

public interface IUnitOfWork : IDisposable
{
    ILinkRepository Links { get; }
    IOutboxRepository Outboxes { get; }

    Task BeginAsync(CancellationToken cancellationToken = default);
    Task CommitAsync(CancellationToken cancellationToken = default);
}
