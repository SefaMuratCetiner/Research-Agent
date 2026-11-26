namespace Orchestration.Application.Shared;

public sealed record RunStatusView(
    Guid RunId,
    string Question,
    string Status,
    decimal BudgetUsd,
    decimal SpentUsd,
    decimal ReservedUsd,
    int Findings,
    int CitableFindings,
    IReadOnlyList<StepView> Steps,
    string? FailureCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt);
