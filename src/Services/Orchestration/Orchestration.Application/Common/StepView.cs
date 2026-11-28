namespace Orchestration.Application.Common;

public sealed record StepView(Guid StepId, string Role, string Status, int Attempt, string? SubQuestion, decimal ReservedUsd, decimal ChargedUsd, string? ErrorCode);
