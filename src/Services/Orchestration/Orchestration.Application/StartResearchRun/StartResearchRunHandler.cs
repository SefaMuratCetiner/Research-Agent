using Orchestration.Application.Common;
using Orchestration.Application.RunProgress;
using Orchestration.Domain.Common;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.StartResearchRun;

public sealed class StartResearchRunHandler(
    IResearchRunRepository runs,
    RunProgression progression,
    IOutbox outbox,
    IIdGenerator ids,
    IClock clock,
    OrchestrationOptions options) : ICommandHandler<StartResearchRunCommand, StartResearchRunResponse>
{
    public async Task<Result<StartResearchRunResponse>> Handle(StartResearchRunCommand request, CancellationToken cancellationToken)
    {
        if (request.IdempotencyKey is { Length: > 0 } key
            && await runs.FindByIdempotencyKeyAsync(key, cancellationToken) is { } existing)
        {
            return new StartResearchRunResponse(existing.Id, Created: false);
        }

        var maximum = Money.FromUsd(options.MaxBudgetUsd);
        var budget = request.BudgetUsd is { } requested ? Money.FromUsd(requested) : maximum;
        if (budget.IsPositive && budget < Money.FromUsd(options.MinBudgetUsd))
        {
            return OrchestrationErrors.BudgetTooSmall.WithMessage($"The budget must be at least ${options.MinBudgetUsd:0.00}.");
        }
        var created = ResearchRun.Create(ids.NewId(), request.Question, budget, maximum, request.IdempotencyKey, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var run = created.Value;
        outbox.Enqueue(RunProgression.StartedEvent(run), correlationId: run.Id);
        var saved = await progression.AdvanceAndSaveAsync(run, [], cancellationToken);
        return saved.IsFailure ? saved.Error : new StartResearchRunResponse(run.Id, Created: true);
    }
}
