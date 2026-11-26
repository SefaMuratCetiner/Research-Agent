using ResearchAgent.SharedKernel;

namespace Orchestration.Domain;

/// <summary>
/// How the run's budget is split. Shares are of the total budget; verification, synthesis and the report check are
/// held back before sub-research is funded, so the last steps are always affordable.
/// </summary>
public sealed record BudgetPolicy(
    decimal PlannerShare,
    decimal VerifierShare,
    decimal SynthesizerShare,
    decimal CheckerShare,
    Money MinimumStepBudget,
    int MaxSubQuestions)
{
    public static BudgetPolicy Default { get; } = new(0.06m, 0.14m, 0.20m, 0.10m, Money.FromUsd(0.005m), 6);

    public Money HoldBack(Money total, params StepRole[] roles) =>
        roles.Aggregate(Money.Zero, (sum, role) => sum + total * Share(role));

    public decimal Share(StepRole role) => role switch
    {
        StepRole.Planner => PlannerShare,
        StepRole.Verifier => VerifierShare,
        StepRole.Synthesizer => SynthesizerShare,
        StepRole.ReportChecker => CheckerShare,
        _ => 0m,
    };
}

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

public sealed record RunPolicies(BudgetPolicy Budget, LeasePolicy Lease)
{
    public static RunPolicies Default { get; } = new(BudgetPolicy.Default, LeasePolicy.Default);
}
