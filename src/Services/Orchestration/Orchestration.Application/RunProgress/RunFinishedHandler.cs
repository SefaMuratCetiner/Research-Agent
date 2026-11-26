using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RunProgress;

/// <summary>
/// Publishes the run's outcome to other services (Knowledge archives it, Provenance records it) and tells
/// watching clients the run is over, with a link to the report when there is one.
/// </summary>
public sealed class RunFinishedHandler(IOutbox outbox, IRunEventLog events, IClock clock) : IDomainEventHandler<RunFinished>
{
    public async Task HandleAsync(RunFinished domainEvent, CancellationToken cancellationToken)
    {
        var run = domainEvent.Run;
        outbox.Enqueue(ContractMapping.CompletedEvent(run, clock.UtcNow), correlationId: run.Id);
        await events.AppendAsync(run.Id, "run_finished", new
        {
            status = run.Status.ToContract(),
            failureCode = run.FailureCode,
            spentUsd = run.Charged.Usd,
            report = run.ReportJson is null ? null : $"/research-runs/{run.Id}/report",
        }, cancellationToken);
    }
}
