using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RunProgress;

/// <summary>
/// The one place where a changed run is persisted: it advances the state machine, queues a command for every step
/// to dispatch, publishes the run's domain events to their handlers (progress events, integration events), and
/// saves the aggregate. All of it commits in the caller's unit of work.
/// </summary>
public sealed class RunProgression(
    IResearchRunRepository runs,
    IOutbox outbox,
    IPublisher publisher,
    IIdGenerator ids,
    IClock clock,
    RunPolicies policies)
{
    public async Task<Result> AdvanceAndSaveAsync(ResearchRun run, IReadOnlyList<RunStep> alsoDispatch, CancellationToken cancellationToken)
    {
        var dispatch = alsoDispatch.Concat(run.Advance(ids.NewId, clock.UtcNow, policies)).ToList();

        foreach (var step in dispatch)
        {
            outbox.Enqueue(ContractMapping.CommandFor(run, step), correlationId: run.Id);
        }

        // Handlers run here, before the save and inside the same unit of work, so their writes commit with the run.
        foreach (var domainEvent in run.DomainEvents.ToList())
        {
            await publisher.PublishDomainEventAsync(domainEvent, cancellationToken);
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
