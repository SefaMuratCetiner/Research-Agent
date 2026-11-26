using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.RunProgress;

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
