namespace Orchestration.Application.Shared;

public sealed record StepView(Guid StepId, string Role, string Status, int Attempt, string? SubQuestion, decimal ReservedUsd, decimal ChargedUsd, string? ErrorCode);
