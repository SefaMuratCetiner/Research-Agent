using Dapper;
using Npgsql;
using Provenance.Application.Common;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Persistence;

namespace Provenance.Adapters;

public sealed class PostgresLedger(NpgsqlDataSource dataSource, IDbSession session) : ILedger
{
    private const string CostSelect =
        """
        SELECT payload->>'purpose' AS Purpose, payload->>'provider' AS Provider, payload->>'model' AS Model,
               count(*) AS Calls, count(*) FILTER (WHERE (payload->>'cacheHit')::boolean) AS CacheHits,
               coalesce(sum((payload->>'inputTokens')::bigint), 0) AS InputTokens,
               coalesce(sum((payload->>'outputTokens')::bigint), 0) AS OutputTokens,
               coalesce(sum((payload->>'searches')::bigint), 0) AS Searches,
               coalesce(sum((payload->>'costUsd')::numeric), 0) AS CostUsd
        FROM ledger_entries
        """;

    public async Task AppendAsync(Guid messageId, Guid? runId, IIntegrationMessage message, LedgerAudit audit, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO ledger_entries (message_id, run_id, type, payload, recorded_at, trace_id, correlation_id, actor, outcome)
            VALUES (@MessageId, @RunId, @Type, @Payload::jsonb, @Now, @TraceId, @CorrelationId, @Actor, @Outcome)
            ON CONFLICT (message_id) DO NOTHING
            """,
            new
            {
                MessageId = messageId,
                RunId = runId,
                Type = MessageSerializer.TypeName(message),
                Payload = MessageSerializer.Serialize(message),
                Now = now,
                audit.TraceId,
                audit.CorrelationId,
                audit.Actor,
                audit.Outcome,
            },
            transaction, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<LedgerEntry>> TimelineAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<EntryRow>(new CommandDefinition(
            """
            SELECT sequence AS Sequence, message_id AS MessageId, run_id AS RunId, type AS Type, payload::text AS PayloadJson, recorded_at AS RecordedAt,
                   trace_id AS TraceId, correlation_id AS CorrelationId, actor AS Actor, outcome AS Outcome
            FROM ledger_entries WHERE run_id = @RunId ORDER BY sequence
            """, new { RunId = runId }, cancellationToken: cancellationToken));
        return rows.Select(r => new LedgerEntry(r.Sequence, r.MessageId, r.RunId, r.Type, r.PayloadJson, r.RecordedAt,
            r.TraceId, r.CorrelationId, r.Actor, r.Outcome)).ToList();
    }

    public async Task<RunCosts> CostsAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var lines = (await connection.QueryAsync<CostRow>(new CommandDefinition(
            CostSelect + " WHERE run_id = @RunId AND type = 'TokenUsageRecordedV1' GROUP BY 1, 2, 3 ORDER BY 9 DESC",
            new { RunId = runId }, cancellationToken: cancellationToken))).Select(ToLine).ToList();
        return new RunCosts(runId, lines.Sum(l => l.CostUsd), lines);
    }

    public async Task<IReadOnlyList<CostLine>> CostsBetweenAsync(DateTimeOffset since, DateTimeOffset until, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CostRow>(new CommandDefinition(
            CostSelect + " WHERE type = 'TokenUsageRecordedV1' AND recorded_at >= @From AND recorded_at < @To GROUP BY 1, 2, 3 ORDER BY 9 DESC",
            new { From = since, To = until }, cancellationToken: cancellationToken))).Select(ToLine).ToList();
    }

    private static CostLine ToLine(CostRow r) =>
        new(r.Purpose ?? "", r.Provider ?? "", r.Model ?? "", r.Calls, r.CacheHits, r.InputTokens, r.OutputTokens, r.Searches, r.CostUsd);

    private sealed class EntryRow
    {
        public string? TraceId { get; init; }
        public Guid? CorrelationId { get; init; }
        public string? Actor { get; init; }
        public string? Outcome { get; init; }
        public long Sequence { get; init; }
        public Guid MessageId { get; init; }
        public Guid? RunId { get; init; }
        public string Type { get; init; } = default!;
        public string PayloadJson { get; init; } = default!;
        public DateTimeOffset RecordedAt { get; init; }
    }

    private sealed class CostRow
    {
        public string? Purpose { get; init; }
        public string? Provider { get; init; }
        public string? Model { get; init; }
        public long Calls { get; init; }
        public long CacheHits { get; init; }
        public long InputTokens { get; init; }
        public long OutputTokens { get; init; }
        public long Searches { get; init; }
        public decimal CostUsd { get; init; }
    }
}
