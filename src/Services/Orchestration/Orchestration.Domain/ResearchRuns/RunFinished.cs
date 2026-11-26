using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

/// <summary>
/// Raised once when the run reaches a terminal status. Carries the finished run, because its handlers publish the
/// whole outcome (report, findings, spend), and the run no longer changes once terminal.
/// </summary>
public sealed record RunFinished(ResearchRun Run) : IDomainEvent
{
    public Guid RunId => Run.Id;

    public RunStatus Status => Run.Status;
}
