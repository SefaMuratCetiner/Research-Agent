using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

public interface IPublisher
{
    /// <summary>Runs every registered handler for the event's runtime type, in registration order.</summary>
    Task PublishDomainEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}
