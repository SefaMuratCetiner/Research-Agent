using Orchestration.Domain.ResearchRuns;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Shared;

public sealed class OrchestrationOptions
{
    public const string SectionName = "Orchestration";

    /// <summary>The cap for any run. A request may ask for less, never more.</summary>
    public decimal MaxBudgetUsd { get; set; } = 0.50m;

    /// <summary>Below this a run cannot pay for one planner call, one sub-question and the checks.</summary>
    public decimal MinBudgetUsd { get; set; } = 0.05m;

    public BudgetShares Budget { get; set; } = new();
    public LeaseSeconds Leases { get; set; } = new();

    public RunPolicies ToPolicies() => new(
        new BudgetPolicy(Budget.Planner, Budget.Verifier, Budget.Synthesizer, Budget.ReportChecker,
            Money.FromUsd(Budget.MinimumStepUsd), Budget.MaxSubQuestions),
        new LeasePolicy(
            TimeSpan.FromSeconds(Leases.Planner), TimeSpan.FromSeconds(Leases.SubResearcher),
            TimeSpan.FromSeconds(Leases.Verifier), TimeSpan.FromSeconds(Leases.Synthesizer),
            TimeSpan.FromSeconds(Leases.ReportChecker), Leases.MaxAttempts, TimeSpan.FromSeconds(Leases.Pickup)));

    public IEnumerable<string> Validate()
    {
        if (MaxBudgetUsd is <= 0 or > 0.50m)
        {
            yield return "Orchestration:MaxBudgetUsd must be above 0 and at most 0.50.";
        }

        if (MinBudgetUsd <= 0 || MinBudgetUsd > MaxBudgetUsd)
        {
            yield return "Orchestration:MinBudgetUsd must be above 0 and at most MaxBudgetUsd.";
        }

        var shares = Budget.Planner + Budget.Verifier + Budget.Synthesizer + Budget.ReportChecker;
        if (shares >= 0.9m)
        {
            yield return "Orchestration:Budget shares leave less than 10% for sub-research.";
        }

        if (Budget.MaxSubQuestions is < 1 or > 10)
        {
            yield return "Orchestration:Budget:MaxSubQuestions must be between 1 and 10.";
        }

        if (Leases.MaxAttempts is < 1 or > 10)
        {
            yield return "Orchestration:Leases:MaxAttempts must be between 1 and 10.";
        }

        if (Leases.Pickup is < 60 or > 86400)
        {
            yield return "Orchestration:Leases:Pickup must be between 60 and 86400 seconds.";
        }
    }

    public sealed class BudgetShares
    {
        public decimal Planner { get; set; } = 0.06m;
        public decimal Verifier { get; set; } = 0.14m;
        public decimal Synthesizer { get; set; } = 0.20m;
        public decimal ReportChecker { get; set; } = 0.10m;
        public decimal MinimumStepUsd { get; set; } = 0.005m;
        public int MaxSubQuestions { get; set; } = 6;
    }

    public sealed class LeaseSeconds
    {
        public int Planner { get; set; } = 180;
        public int SubResearcher { get; set; } = 480;
        public int Verifier { get; set; } = 480;
        public int Synthesizer { get; set; } = 360;
        public int ReportChecker { get; set; } = 360;
        public int MaxAttempts { get; set; } = 3;

        /// <summary>How long a sent step may wait in the queue before a worker starts it.</summary>
        public int Pickup { get; set; } = 1800;
    }
}
