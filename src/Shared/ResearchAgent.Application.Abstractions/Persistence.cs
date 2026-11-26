using ResearchAgent.Contracts;

namespace ResearchAgent.Application.Abstractions;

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

/// <summary>Queues integration messages for the relay to publish after commit.</summary>
public interface IOutbox
{
    void Enqueue(IIntegrationMessage message, Guid? correlationId = null);
}
