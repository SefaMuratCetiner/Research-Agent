namespace Orchestration.Domain.ResearchRuns;

/// <summary>How long each role may run before its step is sent again, and how many attempts it gets.</summary>
public sealed record LeasePolicy(
    TimeSpan Planner,
    TimeSpan SubResearcher,
    TimeSpan Verifier,
    TimeSpan Synthesizer,
    TimeSpan ReportChecker,
    int MaxAttempts)
{
    public static LeasePolicy Default { get; } = new(
        TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(6),
        TimeSpan.FromMinutes(6), 3);

    public TimeSpan For(StepRole role) => role switch
    {
        StepRole.Planner => Planner,
        StepRole.SubResearcher => SubResearcher,
        StepRole.Verifier => Verifier,
        StepRole.Synthesizer => Synthesizer,
        _ => ReportChecker,
    };
}
