using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Knowledge.Application.Common;
using Npgsql;
using Pgvector;
using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Persistence;

namespace Knowledge.Adapters;

public sealed partial class KnowledgeStore(NpgsqlDataSource dataSource, IDbSession session) : IKnowledgeStore
{
    /// <summary>Reciprocal rank fusion constant. 60 is the usual choice; it damps the head of each ranking.</summary>
    internal const int RrfK = 60;
    internal const int CandidatesPerRanking = 50;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private const string FindingColumns =
        """
        f.finding_id AS FindingId, f.run_id AS RunId, f.claim AS Claim, f.quote AS Quote, f.snapshot_id AS SnapshotId,
        f.start_offset AS StartOffset, f.end_offset AS EndOffset, f.url AS Url, f.title AS Title, f.retrieved_at AS RetrievedAt,
        f.content_hash AS ContentHash, f.extracted_by AS ExtractedBy
        """;

    public async Task ArchiveAsync(Guid runId, ArchivedReport? report, IReadOnlyList<FindingV1> findings, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        if (report is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reports (run_id, question, status, title, summary, report, spent_usd, completed_at, archived_at)
                VALUES (@RunId, @Question, @Status, @Title, @Summary, @Report::jsonb, @SpentUsd, @CompletedAt, @Now)
                ON CONFLICT (run_id) DO NOTHING
                """,
                new
                {
                    report.RunId,
                    report.Question,
                    report.Status,
                    report.Title,
                    report.Summary,
                    Report = JsonSerializer.Serialize(report.Report, _json),
                    report.SpentUsd,
                    report.CompletedAt,
                    Now = now
                },
                transaction, cancellationToken: cancellationToken));
        }

        foreach (var f in findings)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO knowledge_findings (finding_id, run_id, claim, quote, snapshot_id, start_offset, end_offset, url, title,
                    retrieved_at, content_hash, extracted_by, archived_at)
                VALUES (@FindingId, @RunId, @Claim, @Quote, @SnapshotId, @StartOffset, @EndOffset, @Url, @Title, @RetrievedAt,
                    @ContentHash, @ExtractedByProvider, @Now)
                ON CONFLICT (finding_id) DO NOTHING
                """,
                new
                {
                    f.FindingId,
                    RunId = runId,
                    f.Claim,
                    f.Quote,
                    f.SnapshotId,
                    f.StartOffset,
                    f.EndOffset,
                    f.Url,
                    f.Title,
                    f.RetrievedAt,
                    f.ContentHash,
                    f.ExtractedByProvider,
                    Now = now
                },
                transaction, cancellationToken: cancellationToken));
        }
    }

    public async Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string query, float[]? queryVector, int top, CancellationToken cancellationToken)
    {
        var tsQuery = ToOrQuery(query);
        if (tsQuery.Length == 0 && queryVector is null)
        {
            return [];
        }

        var textCte = tsQuery.Length == 0
            ? "SELECT NULL::uuid AS finding_id, 0::bigint AS rank WHERE false"
            : """
              SELECT finding_id, row_number() OVER (ORDER BY ts_rank_cd(tsv, q) DESC, finding_id) AS rank
              FROM knowledge_findings, to_tsquery('english', @TsQuery) q
              WHERE tsv @@ q
              ORDER BY ts_rank_cd(tsv, q) DESC, finding_id
              LIMIT @Candidates
              """;
        var vectorCte = queryVector is null
            ? "SELECT NULL::uuid AS finding_id, 0::bigint AS rank WHERE false"
            : """
              SELECT finding_id, row_number() OVER (ORDER BY embedding <=> @Vector) AS rank
              FROM (SELECT finding_id, embedding FROM knowledge_findings WHERE embedding IS NOT NULL
                    ORDER BY embedding <=> @Vector LIMIT @Candidates) nearest
              """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<HitRow>(new CommandDefinition(
            $"""
            WITH text_hits AS ({textCte}),
                 vector_hits AS ({vectorCte}),
                 fused AS (
                     SELECT finding_id, sum(1.0 / (@K + rank))::float8 AS score
                     FROM (SELECT * FROM text_hits UNION ALL SELECT * FROM vector_hits) ranked
                     GROUP BY finding_id)
            SELECT {FindingColumns}, fused.score AS Score
            FROM fused JOIN knowledge_findings f ON f.finding_id = fused.finding_id
            ORDER BY fused.score DESC, f.finding_id
            LIMIT @Top
            """,
            new { TsQuery = tsQuery, Vector = queryVector is null ? null : new Vector(queryVector), Candidates = CandidatesPerRanking, K = RrfK, Top = top },
            cancellationToken: cancellationToken));

        return rows.Select(r => new KnowledgeHit(
            new FindingV1(r.FindingId, r.Claim, r.Quote, r.SnapshotId, r.StartOffset, r.EndOffset, r.Url, r.Title, r.RetrievedAt, r.ContentHash, r.ExtractedBy),
            r.RunId, r.Score)).ToList();
    }

    public async Task<ArchivedReport?> GetReportAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<ReportRow>(new CommandDefinition(
            """
            SELECT run_id AS RunId, question AS Question, status AS Status, title AS Title, summary AS Summary, report::text AS Report,
                   spent_usd AS SpentUsd, completed_at AS CompletedAt
            FROM reports WHERE run_id = @RunId
            """, new { RunId = runId }, cancellationToken: cancellationToken));
        return row is null
            ? null
            : new ArchivedReport(row.RunId, row.Question, row.Status, row.Title, row.Summary,
                JsonSerializer.Deserialize<ReportV1>(row.Report, _json)!, row.SpentUsd, row.CompletedAt);
    }

    public async Task<IReadOnlyList<ReportSummary>> ListReportsAsync(int limit, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ReportRow>(new CommandDefinition(
            """
            SELECT run_id AS RunId, question AS Question, status AS Status, title AS Title, summary AS Summary, '' AS Report,
                   spent_usd AS SpentUsd, completed_at AS CompletedAt
            FROM reports ORDER BY completed_at DESC LIMIT @Limit
            """, new { Limit = limit }, cancellationToken: cancellationToken));
        return rows.Select(r => new ReportSummary(r.RunId, r.Question, r.Status, r.Title, r.SpentUsd, r.CompletedAt)).ToList();
    }

    public async Task<IReadOnlyList<PendingEmbedding>> PendingEmbeddingsAsync(int limit, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<PendingRow>(new CommandDefinition(
            """
            SELECT finding_id AS FindingId, claim || E'\n' || quote AS Text
            FROM knowledge_findings WHERE embedding IS NULL ORDER BY archived_at LIMIT @Limit
            """, new { Limit = limit }, cancellationToken: cancellationToken));
        return rows.Select(r => new PendingEmbedding(r.FindingId, r.Text)).ToList();
    }

    public async Task SaveEmbeddingsAsync(IReadOnlyList<(Guid FindingId, float[] Vector)> embeddings, string model, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var (findingId, vector) in embeddings)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE knowledge_findings SET embedding = @Vector, embedding_model = @Model WHERE finding_id = @FindingId AND embedding IS NULL",
                new { FindingId = findingId, Vector = new Vector(vector), Model = model }, transaction, cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Words of the query joined with OR, as a safe to_tsquery string. A question rarely has all its words in one
    /// finding, so AND (websearch_to_tsquery) would miss most of them; ranking does the rest.
    /// </summary>
    internal static string ToOrQuery(string query) =>
        string.Join(" | ", Words().Matches(query.ToLowerInvariant()).Select(m => m.Value).Where(w => w.Length > 1).Distinct().Take(32));

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Words();

    private sealed class HitRow
    {
        public Guid FindingId { get; init; }
        public Guid RunId { get; init; }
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
        public double Score { get; init; }
    }

    private sealed class ReportRow
    {
        public Guid RunId { get; init; }
        public string Question { get; init; } = default!;
        public string Status { get; init; } = default!;
        public string Title { get; init; } = default!;
        public string Summary { get; init; } = default!;
        public string Report { get; init; } = default!;
        public decimal SpentUsd { get; init; }
        public DateTimeOffset CompletedAt { get; init; }
    }

    private sealed class PendingRow
    {
        public Guid FindingId { get; init; }
        public string Text { get; init; } = default!;
    }
}
