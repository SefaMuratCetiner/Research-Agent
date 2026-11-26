using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.StartResearchRun;

/// <summary>Starts a run. The same idempotency key returns the run it created before, so retries never pay twice.</summary>
public sealed record StartResearchRunCommand(string Question, decimal? BudgetUsd, string? IdempotencyKey)
    : ICommand<StartResearchRunResponse>;
