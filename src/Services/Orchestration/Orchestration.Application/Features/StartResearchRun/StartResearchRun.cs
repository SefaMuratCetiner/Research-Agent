using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.StartResearchRun;

/// <summary>Starts a run. The same idempotency key returns the run it created before, so retries never pay twice.</summary>
public sealed record StartResearchRunCommand(string Question, decimal? BudgetUsd, string? IdempotencyKey)
    : IRequest<Result<StartResearchRunResponse>>, ITransactionalRequest;

public sealed record StartResearchRunResponse(Guid RunId, bool Created);

public sealed class StartResearchRunValidator : IValidator<StartResearchRunCommand>
{
    public IReadOnlyList<ValidationFailure> Validate(StartResearchRunCommand request)
    {
        var failures = new List<ValidationFailure>();
        if (request.IdempotencyKey is { Length: > 200 })
        {
            failures.Add(new("idempotencyKey", "Must be at most 200 characters."));
        }

        return failures;
    }
}

public sealed class StartResearchRunHandler(
    IResearchRunRepository runs,
    RunProgression progression,
    IOutbox outbox,
    IIdGenerator ids,
    IClock clock,
    OrchestrationOptions options) : IRequestHandler<StartResearchRunCommand, Result<StartResearchRunResponse>>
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
