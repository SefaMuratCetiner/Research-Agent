using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Runs;

/// <summary>
/// The one place where a changed run is persisted: it advances the state machine, queues a command for every step
/// to dispatch, turns domain events into progress events and integration events, and saves the aggregate. All of it
/// commits in the caller's unit of work.
/// </summary>
public sealed class RunProgression(
    IResearchRunRepository runs,
    IRunEventLog events,
    IOutbox outbox,
    IIdGenerator ids,
    IClock clock,
    RunPolicies policies)
{
    public async Task<Result> AdvanceAndSaveAsync(ResearchRun run, IReadOnlyList<RunStep> alsoDispatch, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var dispatch = alsoDispatch.Concat(run.Advance(ids.NewId, now, policies)).ToList();

        foreach (var step in dispatch)
        {
            outbox.Enqueue(ContractMapping.CommandFor(run, step), correlationId: run.Id);
        }

        foreach (var domainEvent in run.DomainEvents)
        {
            switch (domainEvent)
            {
                case RunStatusChanged changed:
                    await events.AppendAsync(run.Id, "status", new
                    {
                        from = changed.From.ToContract(),
                        to = changed.To.ToContract(),
                        failureCode = run.FailureCode,
                    }, cancellationToken);
                    break;
                case StepDispatched dispatched:
                    await events.AppendAsync(run.Id, "step_dispatched", new
                    {
                        stepId = dispatched.Step.Id,
                        role = dispatched.Step.Role.ToContract(),
                        attempt = dispatched.Step.Attempt,
                        subQuestion = dispatched.Step.SubQuestion,
                        reservedUsd = dispatched.Step.Reserved.Usd,
                    }, cancellationToken);
                    break;
                case StepSettled settled:
                    await events.AppendAsync(run.Id, "step_settled", new
                    {
                        stepId = settled.StepId,
                        role = settled.Role.ToContract(),
                        status = settled.Status.ToString().ToLowerInvariant(),
                        chargedUsd = settled.Charged.Usd,
                        spentUsd = run.Charged.Usd,
                    }, cancellationToken);
                    break;
                case RunFinished finished:
                    outbox.Enqueue(ContractMapping.CompletedEvent(run, now), correlationId: run.Id);
                    await events.AppendAsync(run.Id, "run_finished", new
                    {
                        status = finished.Status.ToContract(),
                        failureCode = run.FailureCode,
                        spentUsd = run.Charged.Usd,
                        report = run.ReportJson is null ? null : $"/research-runs/{run.Id}/report",
                    }, cancellationToken);
                    break;
            }
        }

        var saved = await runs.SaveAsync(run, cancellationToken);
        if (saved.IsSuccess)
        {
            run.ClearDomainEvents();
        }

        return saved;
    }

    public static ResearchRunStartedV1 StartedEvent(ResearchRun run) => new(run.Id, run.Question, run.Budget.Usd, run.CreatedAt);
}
