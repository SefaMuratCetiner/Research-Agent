using Orchestration.Application.Common;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.RunProgress;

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
