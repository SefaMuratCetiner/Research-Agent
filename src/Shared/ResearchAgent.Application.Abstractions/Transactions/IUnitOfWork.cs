
namespace ResearchAgent.Application.Abstractions.Transactions;

/// <summary>
/// One database transaction per request or message. Outbox messages written through <see cref="IOutbox"/> are
/// committed in the same transaction as the state change, so both happen or neither.
/// </summary>
public interface IUnitOfWork
{
    Task CommitAsync(CancellationToken cancellationToken);
    Task RollbackAsync(CancellationToken cancellationToken);
    bool HasCommitted { get; }
}
