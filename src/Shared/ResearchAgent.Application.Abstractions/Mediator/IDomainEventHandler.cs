using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>
/// Reacts to a domain event inside the same unit of work that raised it, before the commit,
/// so the side effects (outbox rows, event log rows) commit or roll back together with the change.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
