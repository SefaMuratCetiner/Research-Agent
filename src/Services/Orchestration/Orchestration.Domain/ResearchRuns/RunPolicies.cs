namespace Orchestration.Domain.ResearchRuns;

public sealed record RunPolicies(BudgetPolicy Budget, LeasePolicy Lease)
{
    public static RunPolicies Default { get; } = new(BudgetPolicy.Default, LeasePolicy.Default);
}
