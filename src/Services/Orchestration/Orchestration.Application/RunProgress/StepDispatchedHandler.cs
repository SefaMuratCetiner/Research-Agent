using Orchestration.Application.Common;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.RunProgress;

/// <summary>Streams a dispatched (or re-dispatched) step to clients watching the run.</summary>
public sealed class StepDispatchedHandler(IRunEventLog events) : IDomainEventHandler<StepDispatched>
{
    public Task HandleAsync(StepDispatched domainEvent, CancellationToken cancellationToken) =>
        events.AppendAsync(domainEvent.RunId, "step_dispatched", new
        {
            stepId = domainEvent.Step.Id,
            role = domainEvent.Step.Role.ToContract(),
            attempt = domainEvent.Step.Attempt,
            subQuestion = domainEvent.Step.SubQuestion,
            reservedUsd = domainEvent.Step.Reserved.Usd,
        }, cancellationToken);
}
