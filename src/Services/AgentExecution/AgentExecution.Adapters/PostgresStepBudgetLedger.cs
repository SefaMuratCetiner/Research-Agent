using AgentExecution.Application.Shared;
using Dapper;
using Npgsql;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Adapters;

/// <summary>
/// The step budget ledger in <c>step_budgets</c>. Reservations and commits are single autocommit statements, so every
/// attempt of a step sees the others at once and the cap check is atomic. Closing a step and marking a run finished
/// run in the caller's unit of work.
/// </summary>
public sealed class PostgresStepBudgetLedger(NpgsqlDataSource dataSource, IDbSession session) : IStepBudgetLedger
{
    public async Task<StepBudgetState> OpenAsync(Guid runId, Guid stepId, Money cap, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var state = await connection.QuerySingleAsync<(bool Closed, bool RunFinished)>(new CommandDefinition(
            """
            WITH opened AS (
                INSERT INTO step_budgets (step_id, run_id, cap_usd, opened_at) VALUES (@StepId, @RunId, @Cap, @Now)
                ON CONFLICT (step_id) DO NOTHING)
            SELECT EXISTS (SELECT 1 FROM step_budgets WHERE step_id = @StepId AND closed_at IS NOT NULL) AS closed,
                   EXISTS (SELECT 1 FROM finished_runs WHERE run_id = @RunId) AS runfinished
            """, new { StepId = stepId, RunId = runId, Cap = cap.Usd, Now = now }, cancellationToken: cancellationToken));
        return state.RunFinished ? StepBudgetState.RunFinished
            : state.Closed ? StepBudgetState.Closed
            : StepBudgetState.Open;
    }

    public async Task<ReserveOutcome> TryReserveAsync(Guid stepId, Money amount, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var reserved = await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE step_budgets b SET reserved_usd = reserved_usd + @Amount
            WHERE b.step_id = @StepId AND b.closed_at IS NULL
              AND NOT EXISTS (SELECT 1 FROM finished_runs f WHERE f.run_id = b.run_id)
              AND b.spent_usd + b.reserved_usd + @Amount <= b.cap_usd
            """, new { StepId = stepId, Amount = amount.Usd }, cancellationToken: cancellationToken));
        if (reserved == 1)
        {
            return ReserveOutcome.Reserved;
        }

        var stopped = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT b.closed_at IS NOT NULL OR EXISTS (SELECT 1 FROM finished_runs f WHERE f.run_id = b.run_id)
            FROM step_budgets b WHERE b.step_id = @StepId
            """, new { StepId = stepId }, cancellationToken: cancellationToken));
        return stopped ? ReserveOutcome.Stopped : ReserveOutcome.OverCap;
    }

    public async Task CommitAsync(Guid stepId, Money reserved, Money actual, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE step_budgets SET reserved_usd = GREATEST(reserved_usd - @Reserved, 0), spent_usd = spent_usd + @Actual
            WHERE step_id = @StepId
            """, new { StepId = stepId, Reserved = reserved.Usd, Actual = actual.Usd }, cancellationToken: cancellationToken));
    }

    public async Task ReleaseAsync(Guid stepId, Money reserved, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE step_budgets SET reserved_usd = GREATEST(reserved_usd - @Reserved, 0) WHERE step_id = @StepId",
            new { StepId = stepId, Reserved = reserved.Usd }, cancellationToken: cancellationToken));
    }

    public async Task<Money> RemainingAsync(Guid stepId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var remaining = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            "SELECT GREATEST(cap_usd - spent_usd - reserved_usd, 0) FROM step_budgets WHERE step_id = @StepId",
            new { StepId = stepId }, cancellationToken: cancellationToken));
        return Money.FromUsd(remaining ?? 0m);
    }

    public async Task<Money?> CloseAsync(Guid stepId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        var charge = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            """
            UPDATE step_budgets SET closed_at = @Now
            WHERE step_id = @StepId AND closed_at IS NULL
            RETURNING spent_usd + reserved_usd
            """, new { StepId = stepId, Now = now }, transaction, cancellationToken: cancellationToken));
        return charge is { } usd ? Money.FromUsd(usd) : null;
    }

    public async Task MarkRunFinishedAsync(Guid runId, DateTimeOffset finishedAt, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO finished_runs (run_id, finished_at) VALUES (@RunId, @FinishedAt) ON CONFLICT (run_id) DO NOTHING",
            new { RunId = runId, FinishedAt = finishedAt }, transaction, cancellationToken: cancellationToken));
    }
}
