using Dapper;
using Npgsql;
using ResearchAgent.Persistence;
using Sources.Application.Shared;

namespace Sources.Adapters;

public sealed class SnapshotStore(NpgsqlDataSource dataSource, IDbSession session) : ISnapshotStore
{
    private const string Columns =
        """
        id AS Id, run_id AS RunId, url AS Url, final_url AS FinalUrl, title AS Title, text AS Text, content_hash AS ContentHash,
        content_type AS ContentType, status_code AS StatusCode, retrieved_at AS RetrievedAt
        """;

    public async Task<Snapshot?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM snapshots WHERE id = @Id", new { Id = id }, cancellationToken: cancellationToken));
        return row?.ToSnapshot();
    }

    public async Task<Snapshot?> FindAsync(Guid runId, string url, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM snapshots WHERE run_id = @RunId AND url = @Url", new { RunId = runId, Url = url }, cancellationToken: cancellationToken));
        return row?.ToSnapshot();
    }

    public async Task<Snapshot> AddAsync(Snapshot snapshot, CancellationToken cancellationToken)
    {
        var (connection, transaction) = await session.GetAsync(cancellationToken);
        var inserted = await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO snapshots (id, run_id, url, final_url, title, text, content_hash, content_type, status_code, retrieved_at)
            VALUES (@Id, @RunId, @Url, @FinalUrl, @Title, @Text, @ContentHash, @ContentType, @StatusCode, @RetrievedAt)
            ON CONFLICT (run_id, url) WHERE run_id IS NOT NULL DO NOTHING
            """, snapshot, transaction, cancellationToken: cancellationToken));
        if (inserted == 1)
        {
            return snapshot;
        }

        var winner = await connection.QuerySingleAsync<Row>(new CommandDefinition(
            $"SELECT {Columns} FROM snapshots WHERE run_id = @RunId AND url = @Url", new { snapshot.RunId, snapshot.Url }, transaction,
            cancellationToken: cancellationToken));
        return winner.ToSnapshot();
    }

    private sealed class Row
    {
        public Guid Id { get; init; }
        public Guid? RunId { get; init; }
        public string Url { get; init; } = default!;
        public string FinalUrl { get; init; } = default!;
        public string Title { get; init; } = default!;
        public string Text { get; init; } = default!;
        public string ContentHash { get; init; } = default!;
        public string ContentType { get; init; } = default!;
        public int StatusCode { get; init; }
        public DateTimeOffset RetrievedAt { get; init; }

        public Snapshot ToSnapshot() => new(Id, RunId, Url, FinalUrl, Title, Text, ContentHash, ContentType, StatusCode, RetrievedAt);
    }
}
