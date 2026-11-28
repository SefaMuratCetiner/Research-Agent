using Orchestration.Domain.Common;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.SharedKernel;

namespace Orchestration.Tests.Domain.ResearchRuns;

public sealed class ResearchRunTests
{
    private static readonly DateTimeOffset _t0 = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly RunPolicies _policies = RunPolicies.Default;
    private static readonly Money _max = Money.FromUsd(0.50m);

    private static ResearchRun NewRun(decimal budget = 0.50m) =>
        ResearchRun.Create(Guid.NewGuid(), "What changed in .NET 10?", Money.FromUsd(budget), _max, null, _t0).Value;

    private static Finding NewFinding(Guid? stepId = null, string provider = "anthropic") =>
        new(Guid.NewGuid(), stepId, "A claim.", "A quote that is long enough.", Guid.NewGuid(), 0, 28, "https://example.org", "Example",
            _t0, "sha256:abc", provider);

    [Fact]
    public void Create_rejects_a_budget_above_the_maximum()
    {
        var result = ResearchRun.Create(Guid.NewGuid(), "q", Money.FromUsd(0.51m), _max, null, _t0);
        Assert.Equal(OrchestrationErrors.BudgetOutOfRange, result.Error);
    }

    [Fact]
    public void Create_rejects_an_empty_question()
    {
        var result = ResearchRun.Create(Guid.NewGuid(), "   ", Money.FromUsd(0.10m), _max, null, _t0);
        Assert.Equal(OrchestrationErrors.QuestionRequired, result.Error);
    }

    [Fact]
    public void First_advance_dispatches_the_planner_with_its_share()
    {
        var run = NewRun();
        var steps = run.Advance(Guid.NewGuid, _t0, _policies);

        var planner = Assert.Single(steps);
        Assert.Equal(StepRole.Planner, planner.Role);
        Assert.Equal(Money.FromUsd(0.03m), planner.Reserved);
        Assert.Equal(RunStatus.Planning, run.Status);
        Assert.Empty(run.Advance(Guid.NewGuid, _t0, _policies)); // Nothing more while the planner is open.
    }

    [Fact]
    public void A_full_run_completes_and_never_spends_past_its_budget()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var plan = Enumerable.Range(1, 3).Select(i => new SubQuestion($"Sub {i}", [$"query {i}"])).ToList();
        Assert.True(run.RecordPlan(planner.Id, 1, plan, [], Money.FromUsd(0.01m), _t0, _policies).IsSuccess);

        var researchers = run.Advance(Guid.NewGuid, _t0, _policies);
        Assert.Equal(3, researchers.Count);
        Assert.All(researchers, s => Assert.Equal(StepRole.SubResearcher, s.Role));
        Assert.True(run.Reserved + run.Charged <= run.Budget);

        var findings = new List<Finding>();
        foreach (var step in researchers)
        {
            var found = new[] { NewFinding(step.Id) };
            findings.AddRange(found);
            Assert.True(run.RecordSubResearch(step.Id, 1, found, Money.FromUsd(0.02m), _t0).IsSuccess);
            Assert.True(step == researchers[^1] || run.Advance(Guid.NewGuid, _t0, _policies).Count == 0);
        }

        var verifier = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        Assert.Equal(StepRole.Verifier, verifier.Role);
        var verdicts = findings.ToDictionary(f => f.Id, f => new FindingVerification(true, f == findings[0] ? Support.Partial : Support.Supported, "openai"));
        Assert.True(run.RecordVerification(verifier.Id, 1, verdicts, Money.FromUsd(0.02m), _t0).IsSuccess);
        Assert.Equal(2, run.CitableFindings.Count());

        var synthesizer = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        Assert.Equal(StepRole.Synthesizer, synthesizer.Role);
        Assert.True(run.RecordReport(synthesizer.Id, 1, "{}", Money.FromUsd(0.05m), _t0).IsSuccess);

        var checker = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        Assert.Equal(StepRole.ReportChecker, checker.Role);
        Assert.True(run.RecordCheckedReport(checker.Id, 1, "{\"checked\":true}", Money.FromUsd(0.01m), _t0).IsSuccess);

        Assert.Empty(run.Advance(Guid.NewGuid, _t0, _policies));
        Assert.Equal(RunStatus.Completed, run.Status);
        Assert.Equal(Money.FromUsd(0.15m), run.Charged);
        Assert.Equal("{\"checked\":true}", run.ReportJson);
    }

    [Fact]
    public void Plan_with_only_reused_findings_skips_research_and_goes_to_verification()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordPlan(planner.Id, 1, [], [NewFinding()], Money.FromUsd(0.01m), _t0, _policies);

        var next = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        Assert.Equal(StepRole.Verifier, next.Role);
    }

    [Fact]
    public void Empty_plan_without_findings_fails_the_run()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordPlan(planner.Id, 1, [], [], Money.FromUsd(0.01m), _t0, _policies);

        Assert.Empty(run.Advance(Guid.NewGuid, _t0, _policies));
        Assert.Equal(RunStatus.Failed, run.Status);
        Assert.Equal(OrchestrationErrors.NoPlan.Code, run.FailureCode);
    }

    [Fact]
    public void A_small_budget_dispatches_fewer_sub_researchers()
    {
        var run = NewRun(0.05m);
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var plan = Enumerable.Range(1, 6).Select(i => new SubQuestion($"Sub {i}", ["q"])).ToList();
        run.RecordPlan(planner.Id, 1, plan, [], Money.Zero, _t0, _policies);

        var researchers = run.Advance(Guid.NewGuid, _t0, _policies);
        Assert.Equal(5, researchers.Count);
        Assert.All(researchers, s => Assert.True(s.Reserved >= _policies.Budget.MinimumStepBudget));
    }

    [Fact]
    public void A_failed_sub_researcher_does_not_fail_the_run()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordPlan(planner.Id, 1, [new SubQuestion("a", ["a"]), new SubQuestion("b", ["b"])], [], Money.Zero, _t0, _policies);
        var researchers = run.Advance(Guid.NewGuid, _t0, _policies);

        run.RecordStepFailure(researchers[0].Id, 1, "agent.no_sources", Money.FromUsd(0.01m), _t0);
        run.RecordSubResearch(researchers[1].Id, 1, [NewFinding(researchers[1].Id)], Money.FromUsd(0.01m), _t0);

        Assert.Equal(StepRole.Verifier, run.Advance(Guid.NewGuid, _t0, _policies).Single().Role);
        Assert.False(run.Status.IsTerminal());
    }

    [Fact]
    public void A_failed_planner_fails_the_run()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordStepFailure(planner.Id, 1, "ai.refused", Money.Zero, _t0);
        Assert.Equal(RunStatus.Failed, run.Status);
        Assert.Equal("ai.refused", run.FailureCode);
    }

    [Fact]
    public void An_expired_lease_is_dispatched_again_then_fails_after_the_last_attempt()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var later = _t0 + _policies.Lease.Pickup + TimeSpan.FromSeconds(1);

        var again = run.RenewExpiredLeases(later, _policies).Single();
        Assert.Equal(planner.Id, again.Id);
        Assert.Equal(2, again.Attempt);

        var time = later;
        for (var attempt = 2; attempt <= _policies.Lease.MaxAttempts; attempt++)
        {
            time += _policies.Lease.Pickup + TimeSpan.FromSeconds(1);
            run.RenewExpiredLeases(time, _policies);
        }

        Assert.Equal(RunStatus.Failed, run.Status);
        Assert.Equal(OrchestrationErrors.LeaseExpired.Code, run.FailureCode);

        // A lost attempt may still be spending, so its whole reservation is charged, never freed; and a redispatch
        // reserved nothing extra (all attempts share the one step budget).
        Assert.Equal(planner.Reserved, run.Charged);
    }

    [Fact]
    public void A_step_waiting_in_the_queue_keeps_its_pickup_lease_until_a_worker_starts_it()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var role = _policies.Lease.For(StepRole.Planner);

        // Longer than the planner's lease but within the pickup allowance: still waiting, not lost.
        Assert.Empty(run.RenewExpiredLeases(_t0 + role + TimeSpan.FromSeconds(1), _policies));

        var started = _t0 + TimeSpan.FromMinutes(10);
        Assert.True(run.MarkStepStarted(planner.Id, 1, started, _policies).IsSuccess);
        Assert.Equal(started + role, planner.LeaseUntil);
        Assert.Empty(run.RenewExpiredLeases(started + role - TimeSpan.FromSeconds(1), _policies));

        var again = Assert.Single(run.RenewExpiredLeases(started + role + TimeSpan.FromSeconds(1), _policies));
        Assert.Equal(2, again.Attempt);

        // A start notice from the lost attempt changes nothing.
        var before = planner.LeaseUntil;
        Assert.Equal(OrchestrationErrors.StaleStepResult, run.MarkStepStarted(planner.Id, 1, started + role + TimeSpan.FromMinutes(1), _policies).Error);
        Assert.Equal(before, planner.LeaseUntil);
    }

    [Fact]
    public void A_start_notice_for_a_settled_step_is_stale()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordStepFailure(planner.Id, 1, "ai.refused", Money.Zero, _t0);

        Assert.True(run.MarkStepStarted(planner.Id, 1, _t0, _policies).IsFailure);
    }

    [Fact]
    public void A_late_result_from_an_earlier_attempt_wins_while_the_step_is_open_and_later_ones_are_stale()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var later = _t0 + _policies.Lease.Pickup + TimeSpan.FromSeconds(1);
        run.RenewExpiredLeases(later, _policies);

        var plan = new[] { new SubQuestion("a", ["a"]) };
        Assert.True(run.RecordPlan(planner.Id, 1, plan, [], Money.FromUsd(0.01m), later, _policies).IsSuccess);
        Assert.Equal(OrchestrationErrors.StaleStepResult, run.RecordPlan(planner.Id, 2, plan, [], Money.FromUsd(0.01m), later, _policies).Error);
        Assert.Equal(Money.FromUsd(0.01m), run.Charged);
    }

    [Fact]
    public void Synthesis_needs_at_least_one_citable_finding()
    {
        var run = NewRun();
        var planner = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        var finding = NewFinding();
        run.RecordPlan(planner.Id, 1, [], [finding], Money.Zero, _t0, _policies);
        var verifier = run.Advance(Guid.NewGuid, _t0, _policies).Single();
        run.RecordVerification(verifier.Id, 1,
            new Dictionary<Guid, FindingVerification> { [finding.Id] = new(false, Support.Supported, "openai") }, Money.Zero, _t0);

        Assert.Empty(run.Advance(Guid.NewGuid, _t0, _policies));
        Assert.Equal(OrchestrationErrors.NoVerifiedFindings.Code, run.FailureCode);
    }

    [Fact]
    public void Cancel_settles_open_steps_and_ends_the_run()
    {
        var run = NewRun();
        run.Advance(Guid.NewGuid, _t0, _policies);
        Assert.True(run.Cancel(_t0).IsSuccess);
        Assert.Equal(RunStatus.Cancelled, run.Status);
        Assert.Equal(Money.Zero, run.Reserved);
        Assert.Equal(OrchestrationErrors.RunFinished, run.Cancel(_t0).Error);
    }
}
