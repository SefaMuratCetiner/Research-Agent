using Dapper;
using Npgsql;
using Orchestration.Application.Abstractions;

namespace Orchestration.Adapters;

/// <summary>Read side over the orchestration tables. Uses its own connection; never opens a write transaction.</summary>
public sealed class RunQueries(NpgsqlDataSource dataSource) : IRunQueries
{
    private sealed class RunRow
    {
        public Guid Id { get; init; }
        public string Question { get; init; } = default!;
        public string Status { get; init; } = default!;
        public decimal BudgetUsd { get; init; }
        public string? FailureCode { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
        public DateTimeOffset? CompletedAt { get; init; }
        public int Findings { get; init; }
        public int CitableFindings { get; init; }
    }

    private sealed class StepRow
    {
        public Guid Id { get; init; }
        public string Role { get; init; } = default!;
        public string Status { get; init; } = default!;
        public int Attempt { get; init; }
        public string? SubQuestion { get; init; }
        public decimal ReservedUsd { get; init; }
        public decimal ChargedUsd { get; init; }
        public string? ErrorCode { get; init; }
    }

    public async Task<RunStatusView?> GetStatusAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var run = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition(
            """
            SELECT r.id, r.question, r.status, r.budget_usd AS budgetusd, r.failure_code AS failurecode,
                   r.created_at AS createdat, r.updated_at AS updatedat, r.completed_at AS completedat,
                   (SELECT count(*)::int FROM findings f WHERE f.run_id = r.id) AS findings,
                   (SELECT count(*)::int FROM findings f WHERE f.run_id = r.id AND f.quote_matched AND f.support = 'Supported') AS citablefindings
            FROM research_runs r WHERE r.id = @RunId
            """, new { RunId = runId }, cancellationToken: cancellationToken));
        if (run is null)
        {
            return null;
        }

        var steps = (await connection.QueryAsync<StepRow>(new CommandDefinition(
            """
            SELECT id, role, status, attempt, sub_question AS subquestion, reserved_usd AS reservedusd,
                   charged_usd AS chargedusd, error_code AS errorcode
            FROM run_steps WHERE run_id = @RunId ORDER BY dispatched_at, id
            """, new { RunId = runId }, cancellationToken: cancellationToken))).ToList();

        var spent = steps.Sum(s => s.ChargedUsd);
        var reserved = steps.Where(s => s.Status == "Dispatched").Sum(s => s.ReservedUsd);
        return new RunStatusView(run.Id, run.Question, ToSnake(run.Status), run.BudgetUsd, spent, reserved, run.Findings,
            run.CitableFindings,
            steps.Select(s => new StepView(s.Id, ToSnake(s.Role), s.Status.ToLowerInvariant(), s.Attempt, s.SubQuestion,
                s.ReservedUsd, s.ChargedUsd, s.ErrorCode)).ToList(),
            run.FailureCode, run.CreatedAt, run.UpdatedAt, run.CompletedAt);
    }

    public async Task<RunReportView?> GetReportAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<(string Status, string? Report)>(new CommandDefinition(
            "SELECT status, report::text FROM research_runs WHERE id = @RunId",
            new { RunId = runId }, cancellationToken: cancellationToken));
        return row.Report is null ? null : new RunReportView(runId, ToSnake(row.Status), row.Report);
    }

    public async Task<IReadOnlyList<RunEventView>> GetEventsAsync(Guid runId, long afterSequence, int limit, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<EventRow>(new CommandDefinition(
            """
            SELECT sequence, type, data::text AS datajson, occurred_at AS occurredat
            FROM run_events WHERE run_id = @RunId AND sequence > @After ORDER BY sequence LIMIT @Limit
            """, new { RunId = runId, After = afterSequence, Limit = limit }, cancellationToken: cancellationToken)))
            .Select(e => new RunEventView(e.Sequence, e.Type, e.DataJson, e.OccurredAt)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> FindRunsWithExpiredLeasesAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<Guid>(new CommandDefinition(
            """
            SELECT DISTINCT run_id FROM run_steps
            WHERE status = 'Dispatched' AND lease_until <= @Now
            LIMIT @Limit
            """, new { Now = now, Limit = limit }, cancellationToken: cancellationToken))).ToList();
    }

    private sealed class EventRow
    {
        public long Sequence { get; init; }
        public string Type { get; init; } = default!;
        public string DataJson { get; init; } = default!;
        public DateTimeOffset OccurredAt { get; init; }
    }

    private static string ToSnake(string pascal) =>
        string.Concat(pascal.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
