namespace Orchestration.EntryPoints.StartResearchRun;

/// <summary>Request body of POST /research-runs. Shape checks only; business rules live in the use case.</summary>
public sealed record StartResearchRunBody(string? Question, decimal? BudgetUsd);
