using AgentExecution.Application.Common;
using AgentExecution.Application.ExecuteStep;
using AgentExecution.Tests.Fakes;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Application.ExecuteStep;

public sealed class StepScopeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StepInfo Step(Guid runId, Guid stepId, int attempt) => new(runId, stepId, attempt, AgentRoles.SubResearcher, Money.FromUsd(0.10m));

    [Fact]
    public async Task Two_attempts_of_one_step_share_one_cap()
    {
        var ledger = new InMemoryStepBudgetLedger();
        var (run, step) = (Guid.NewGuid(), Guid.NewGuid());
        var first = new StepScope(ledger);
        var second = new StepScope(ledger);
        Assert.Equal(StepBudgetState.Open, await first.OpenAsync(Step(run, step, 1), DateTimeOffset.UtcNow, Ct));
        Assert.Equal(StepBudgetState.Open, await second.OpenAsync(Step(run, step, 2), DateTimeOffset.UtcNow, Ct));

        Assert.True((await first.TryReserveAsync(Money.FromUsd(0.07m), Ct)).IsSuccess);
        var refused = await second.TryReserveAsync(Money.FromUsd(0.07m), Ct);

        Assert.Equal(AiErrors.BudgetExceeded, refused.Error);
        Assert.Equal(Money.FromUsd(0.03m), await second.RemainingAsync(Ct));
    }

    [Fact]
    public async Task Closing_the_step_stops_the_other_attempt_and_charges_what_it_still_holds()
    {
        var ledger = new InMemoryStepBudgetLedger();
        var (run, step) = (Guid.NewGuid(), Guid.NewGuid());
        var winner = new StepScope(ledger);
        var loser = new StepScope(ledger);
        await winner.OpenAsync(Step(run, step, 2), DateTimeOffset.UtcNow, Ct);
        await loser.OpenAsync(Step(run, step, 1), DateTimeOffset.UtcNow, Ct);
        await winner.TryReserveAsync(Money.FromUsd(0.02m), Ct);
        await winner.CommitAsync(Money.FromUsd(0.02m), Money.FromUsd(0.01m), Ct);
        await loser.TryReserveAsync(Money.FromUsd(0.03m), Ct); // Still in flight when the winner reports.

        var charge = await winner.CloseAsync(DateTimeOffset.UtcNow, Ct);

        Assert.Equal(Money.FromUsd(0.04m), charge);
        Assert.Equal(AgentErrors.StepStopped, (await loser.TryReserveAsync(Money.FromUsd(0.001m), Ct)).Error);
        Assert.Null(await loser.CloseAsync(DateTimeOffset.UtcNow, Ct));
    }

    [Fact]
    public async Task A_finished_run_stops_its_steps()
    {
        var ledger = new InMemoryStepBudgetLedger();
        var (run, step) = (Guid.NewGuid(), Guid.NewGuid());
        var scope = new StepScope(ledger);
        await scope.OpenAsync(Step(run, step, 1), DateTimeOffset.UtcNow, Ct);

        await ledger.MarkRunFinishedAsync(run, DateTimeOffset.UtcNow, Ct);

        Assert.Equal(AgentErrors.StepStopped, (await scope.TryReserveAsync(Money.FromUsd(0.001m), Ct)).Error);
    }
}
