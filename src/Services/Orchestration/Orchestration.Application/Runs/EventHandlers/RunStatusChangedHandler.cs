using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;

namespace Orchestration.Application.Runs.EventHandlers;

/// <summary>Streams the status change to clients watching the run.</summary>
public sealed class RunStatusChangedHandler(IRunEventLog events) : IDomainEventHandler<RunStatusChanged>
{
    public Task HandleAsync(RunStatusChanged domainEvent, CancellationToken cancellationToken) =>
        events.AppendAsync(domainEvent.RunId, "status", new
        {
            from = domainEvent.From.ToContract(),
            to = domainEvent.To.ToContract(),
            failureCode = domainEvent.FailureCode,
        }, cancellationToken);
}
