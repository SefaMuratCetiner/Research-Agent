using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;

namespace Orchestration.Application.Runs.EventHandlers;

/// <summary>Streams a settled step and the run's spend so far to clients watching the run.</summary>
public sealed class StepSettledHandler(IRunEventLog events) : IDomainEventHandler<StepSettled>
{
    public Task HandleAsync(StepSettled domainEvent, CancellationToken cancellationToken) =>
        events.AppendAsync(domainEvent.RunId, "step_settled", new
        {
            stepId = domainEvent.StepId,
            role = domainEvent.Role.ToContract(),
            status = domainEvent.Status.ToString().ToLowerInvariant(),
            chargedUsd = domainEvent.Charged.Usd,
            spentUsd = domainEvent.RunCharged.Usd,
        }, cancellationToken);
}
