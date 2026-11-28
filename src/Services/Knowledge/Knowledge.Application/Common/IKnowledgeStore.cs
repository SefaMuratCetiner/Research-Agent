using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.Contracts.Runs;

namespace Knowledge.Application.Common;

/// <summary>Knowledge storage: reports, verified findings with text and vector indexes.</summary>
public interface IKnowledgeStore
{
    /// <summary>Inside the current unit of work. Re-archiving the same run changes nothing.</summary>
    Task ArchiveAsync(Guid runId, ArchivedReport? report, IReadOnlyList<FindingV1> findings, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string query, float[]? queryVector, int top, CancellationToken cancellationToken);
    Task<ArchivedReport?> GetReportAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReportSummary>> ListReportsAsync(int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<PendingEmbedding>> PendingEmbeddingsAsync(int limit, CancellationToken cancellationToken);
    Task SaveEmbeddingsAsync(IReadOnlyList<(Guid FindingId, float[] Vector)> embeddings, string model, CancellationToken cancellationToken);
}
