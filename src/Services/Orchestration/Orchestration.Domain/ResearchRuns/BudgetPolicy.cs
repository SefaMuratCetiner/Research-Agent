using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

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
