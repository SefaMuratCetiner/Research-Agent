using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;

namespace Orchestration.Application.Runs.EventHandlers;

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
