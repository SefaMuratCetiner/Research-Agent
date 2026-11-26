using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions;

/// <summary>
/// Reacts to a domain event inside the same unit of work that raised it, before the commit,
/// so the side effects (outbox rows, event log rows) commit or roll back together with the change.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

public interface IPublisher
{
    /// <summary>Runs every registered handler for the event's runtime type, in registration order.</summary>
    Task PublishDomainEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}
