using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

public sealed record RunStatusChanged(Guid RunId, RunStatus From, RunStatus To, string? FailureCode) : IDomainEvent;
