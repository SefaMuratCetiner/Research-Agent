namespace Orchestration.Domain.ResearchRuns;

/// <summary>
/// How long each role may run once a worker has started it before its step is sent again, how long a sent step may
/// wait in the queue before anyone starts it (<see cref="Pickup"/>), and how many attempts it gets.
/// </summary>
public sealed record LeasePolicy(
    TimeSpan Planner,
    TimeSpan SubResearcher,
    TimeSpan Verifier,
    TimeSpan Synthesizer,
    TimeSpan ReportChecker,
    int MaxAttempts,
    TimeSpan Pickup)
{
    public static LeasePolicy Default { get; } = new(
        TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(6),
        TimeSpan.FromMinutes(6), 3, TimeSpan.FromMinutes(30));

    public TimeSpan For(StepRole role) => role switch
    {
        StepRole.Planner => Planner,
        StepRole.SubResearcher => SubResearcher,
        StepRole.Verifier => Verifier,
        StepRole.Synthesizer => Synthesizer,
        _ => ReportChecker,
    };
}
