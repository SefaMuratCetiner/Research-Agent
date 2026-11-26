using ResearchAgent.SharedKernel;

namespace Orchestration.Domain;

public sealed record RunStatusChanged(Guid RunId, RunStatus From, RunStatus To, string? FailureCode) : IDomainEvent;

public sealed record StepDispatched(Guid RunId, RunStep Step) : IDomainEvent;

/// <summary>A step completed or failed. <paramref name="RunCharged"/> is the run's total spend once this step is charged.</summary>
public sealed record StepSettled(Guid RunId, Guid StepId, StepRole Role, StepStatus Status, Money Charged, Money RunCharged) : IDomainEvent;

/// <summary>
/// Raised once when the run reaches a terminal status. Carries the finished run, because its handlers publish the
/// whole outcome (report, findings, spend), and the run no longer changes once terminal.
/// </summary>
public sealed record RunFinished(ResearchRun Run) : IDomainEvent
{
    public Guid RunId => Run.Id;

    public RunStatus Status => Run.Status;
}
