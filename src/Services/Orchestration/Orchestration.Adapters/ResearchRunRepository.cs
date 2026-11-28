using System.Text.Json;
using Dapper;
using Orchestration.Application.Common;
using Orchestration.Domain.Common;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace Orchestration.Adapters;

/// <summary>
/// Loads a whole run with <c>FOR UPDATE</c>, so results for the same run are applied one at a time (the fan-in
/// barrier), and saves it with an optimistic version check.
/// </summary>
public sealed class ResearchRunRepository(IDbSession session) : IResearchRunRepository
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private sealed class RunRow
    {
        public Guid Id { get; init; }
        public string Question { get; init; } = default!;
        public decimal BudgetUsd { get; init; }
        public string? IdempotencyKey { get; init; }
        public string Status { get; init; } = default!;
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
        public DateTimeOffset? CompletedAt { get; init; }
        public string? FailureCode { get; init; }
        public string? Report { get; init; }
        public string Plan { get; init; } = default!;
        public int Version { get; init; }
    }

    private sealed class StepRow
    {
        public Guid Id { get; init; }
        public Guid RunId { get; init; }
        public string Role { get; init; } = default!;
        public string Status { get; init; } = default!;
        public int Attempt { get; init; }
        public string? SubQuestion { get; init; }
        public string Queries { get; init; } = default!;
        public decimal ReservedUsd { get; init; }
        public decimal ChargedUsd { get; init; }
        public DateTimeOffset DispatchedAt { get; init; }
        public DateTimeOffset LeaseUntil { get; init; }
        public DateTimeOffset? CompletedAt { get; init; }
        public string? ErrorCode { get; init; }
    }

    private sealed class FindingRow
    {
        public Guid Id { get; init; }
        public Guid? StepId { get; init; }
        public string Claim { get; init; } = default!;
        public string Quote { get; init; } = default!;
        public Guid SnapshotId { get; init; }
        public int StartOffset { get; init; }
        public int EndOffset { get; init; }
        public string Url { get; init; } = default!;
        public string Title { get; init; } = default!;
        public DateTimeOffset RetrievedAt { get; init; }
        public string ContentHash { get; init; } = default!;
        public string ExtractedBy { get; init; } = default!;
        public bool? QuoteMatched { get; init; }
        public string? Support { get; init; }
        public string? JudgeProvider { get; init; }
    }

    private sealed record PlanItem(string Text, IReadOnlyList<string> Queries);

    private const string SelectRun =
        """
        SELECT id, question, budget_usd AS budgetusd, idempotency_key AS idempotencykey, status, created_at AS createdat,
               updated_at AS updatedat, completed_at AS completedat, failure_code AS failurecode, report::text AS report,
               plan::text AS plan, version
        FROM research_runs
        """;

    public Task<ResearchRun?> GetAsync(Guid runId, CancellationToken cancellationToken) =>
        LoadAsync(SelectRun + " WHERE id = @Value FOR UPDATE", runId, cancellationToken);

    public Task<ResearchRun?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        LoadAsync(SelectRun + " WHERE idempotency_key = @Value", idempotencyKey, cancellationToken);

    private async Task<ResearchRun?> LoadAsync(string sql, object value, CancellationToken ct)
    {
        var (connection, transaction) = await session.GetAsync(ct);
        var run = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition(sql, new { Value = value }, transaction, cancellationToken: ct));
        if (run is null)
        {
            return null;
        }

        var steps = await connection.QueryAsync<StepRow>(new CommandDefinition(
            """
            SELECT id, run_id AS runid, role, status, attempt, sub_question AS subquestion, queries::text AS queries,
                   reserved_usd AS reservedusd, charged_usd AS chargedusd, dispatched_at AS dispatchedat,
                   lease_until AS leaseuntil, completed_at AS completedat, error_code AS errorcode
            FROM run_steps WHERE run_id = @Id ORDER BY dispatched_at, id
            """, new { run.Id }, transaction, cancellationToken: ct));

        var findings = await connection.QueryAsync<FindingRow>(new CommandDefinition(
            """
            SELECT id, step_id AS stepid, claim, quote, snapshot_id AS snapshotid, start_offset AS startoffset,
                   end_offset AS endoffset, url, title, retrieved_at AS retrievedat, content_hash AS contenthash,
                   extracted_by AS extractedby, quote_matched AS quotematched, support, judge_provider AS judgeprovider
            FROM findings WHERE run_id = @Id ORDER BY retrieved_at, id
            """, new { run.Id }, transaction, cancellationToken: ct));

        var plan = JsonSerializer.Deserialize<List<PlanItem>>(run.Plan, _json) ?? [];
        return ResearchRun.Rehydrate(
            run.Id, run.Version, run.Question, Money.FromUsd(run.BudgetUsd), run.IdempotencyKey,
            Enum.Parse<RunStatus>(run.Status), run.CreatedAt, run.UpdatedAt, run.CompletedAt, run.FailureCode, run.Report,
            plan.Select(p => new SubQuestion(p.Text, p.Queries)),
            steps.Select(s => RunStep.Rehydrate(s.Id, Enum.Parse<StepRole>(s.Role), Enum.Parse<StepStatus>(s.Status),
                s.Attempt, s.SubQuestion, JsonSerializer.Deserialize<List<string>>(s.Queries, _json) ?? [],
                Money.FromUsd(s.ReservedUsd), Money.FromUsd(s.ChargedUsd), s.DispatchedAt, s.LeaseUntil, s.CompletedAt, s.ErrorCode)),
            findings.Select(f => new Finding(f.Id, f.StepId, f.Claim, f.Quote, f.SnapshotId, f.StartOffset, f.EndOffset,
                f.Url, f.Title, f.RetrievedAt, f.ContentHash, f.ExtractedBy,
                f.QuoteMatched is { } matched && f.Support is { } support && f.JudgeProvider is { } judge
                    ? new FindingVerification(matched, Enum.Parse<Support>(support), judge)
                    : null)));
    }

    public async Task<Result> SaveAsync(ResearchRun run, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        var parameters = new
        {
            run.Id,
            run.Question,
            BudgetUsd = run.Budget.Usd,
            run.IdempotencyKey,
            Status = run.Status.ToString(),
            run.CreatedAt,
            run.UpdatedAt,
            run.CompletedAt,
            run.FailureCode,
            Report = run.ReportJson,
            Plan = JsonSerializer.Serialize(run.Plan.Select(p => new PlanItem(p.Text, p.Queries)), _json),
            run.Version,
        };

        int affected;
        if (run.Version == 0)
        {
            affected = await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO research_runs (id, question, budget_usd, idempotency_key, status, created_at, updated_at,
                    completed_at, failure_code, report, plan, version)
                VALUES (@Id, @Question, @BudgetUsd, @IdempotencyKey, @Status, @CreatedAt, @UpdatedAt, @CompletedAt,
                    @FailureCode, @Report::jsonb, @Plan::jsonb, 1)
                """, parameters, transaction, cancellationToken: cancellationToken));
        }
        else
        {
            affected = await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE research_runs SET status = @Status, updated_at = @UpdatedAt, completed_at = @CompletedAt,
                    failure_code = @FailureCode, report = @Report::jsonb, plan = @Plan::jsonb, version = version + 1
                WHERE id = @Id AND version = @Version
                """, parameters, transaction, cancellationToken: cancellationToken));
        }

        if (affected == 0)
        {
            return OrchestrationErrors.ConcurrencyConflict;
        }

        foreach (var step in run.Steps)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO run_steps (id, run_id, role, status, attempt, sub_question, queries, reserved_usd, charged_usd,
                    dispatched_at, lease_until, completed_at, error_code)
                VALUES (@Id, @RunId, @Role, @Status, @Attempt, @SubQuestion, @Queries::jsonb, @ReservedUsd, @ChargedUsd,
                    @DispatchedAt, @LeaseUntil, @CompletedAt, @ErrorCode)
                ON CONFLICT (id) DO UPDATE SET status = EXCLUDED.status, attempt = EXCLUDED.attempt,
                    charged_usd = EXCLUDED.charged_usd, dispatched_at = EXCLUDED.dispatched_at,
                    lease_until = EXCLUDED.lease_until, completed_at = EXCLUDED.completed_at, error_code = EXCLUDED.error_code
                """,
                new
                {
                    step.Id,
                    RunId = run.Id,
                    Role = step.Role.ToString(),
                    Status = step.Status.ToString(),
                    step.Attempt,
                    step.SubQuestion,
                    Queries = JsonSerializer.Serialize(step.Queries, _json),
                    ReservedUsd = step.Reserved.Usd,
                    ChargedUsd = step.Charged.Usd,
                    step.DispatchedAt,
                    step.LeaseUntil,
                    step.CompletedAt,
                    step.ErrorCode,
                }, transaction, cancellationToken: cancellationToken));
        }

        foreach (var finding in run.Findings)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO findings (run_id, id, step_id, claim, quote, snapshot_id, start_offset, end_offset, url, title,
                    retrieved_at, content_hash, extracted_by, quote_matched, support, judge_provider)
                VALUES (@RunId, @Id, @StepId, @Claim, @Quote, @SnapshotId, @StartOffset, @EndOffset, @Url, @Title,
                    @RetrievedAt, @ContentHash, @ExtractedBy, @QuoteMatched, @Support, @JudgeProvider)
                ON CONFLICT (run_id, id) DO UPDATE SET quote_matched = EXCLUDED.quote_matched, support = EXCLUDED.support,
                    judge_provider = EXCLUDED.judge_provider, start_offset = EXCLUDED.start_offset, end_offset = EXCLUDED.end_offset
                """,
                new
                {
                    RunId = run.Id,
                    finding.Id,
                    finding.StepId,
                    finding.Claim,
                    finding.Quote,
                    finding.SnapshotId,
                    finding.StartOffset,
                    finding.EndOffset,
                    finding.Url,
                    finding.Title,
                    finding.RetrievedAt,
                    finding.ContentHash,
                    ExtractedBy = finding.ExtractedByProvider,
                    finding.Verification?.QuoteMatched,
                    Support = finding.Verification?.Support.ToString(),
                    finding.Verification?.JudgeProvider,
                }, transaction, cancellationToken: cancellationToken));
        }

        run.MarkSaved();
        return Result.Success();
    }
}
