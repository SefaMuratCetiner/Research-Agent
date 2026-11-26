using ResearchAgent.SharedKernel;

namespace Orchestration.Domain;

public sealed record RunStatusChanged(Guid RunId, RunStatus From, RunStatus To, string? FailureCode) : IDomainEvent;

public sealed record StepDispatched(Guid RunId, RunStep Step) : IDomainEvent;

public sealed record StepSettled(Guid RunId, Guid StepId, StepRole Role, StepStatus Status, Money Charged) : IDomainEvent;

/// <summary>Raised once when the run reaches a terminal status.</summary>
public sealed record RunFinished(Guid RunId, RunStatus Status) : IDomainEvent;
