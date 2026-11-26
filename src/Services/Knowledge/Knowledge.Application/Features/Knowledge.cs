using ResearchAgent.Ai;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.Features;

/// <summary>
/// Archives a finished run: its report (when it has one) and every verified finding. Findings never go stale, so
/// they stay available for reuse by later runs, whatever the run's own outcome was.
/// </summary>
public sealed class ArchiveRunHandler(IKnowledgeStore store, IClock clock) : IMessageHandler<ResearchRunCompletedV1>
{
    public async Task<Result> HandleAsync(ResearchRunCompletedV1 message, MessageContext context, CancellationToken cancellationToken)
    {
        var report = message.Report is { } r
            ? new ArchivedReport(message.RunId, message.Question, message.Status, r.Title, r.Summary, r, message.SpentUsd, message.CompletedAt)
            : null;
        await store.ArchiveAsync(message.RunId, report, message.VerifiedFindings, clock.UtcNow, cancellationToken);
        return Result.Success();
    }
}

/// <summary>Hybrid recall: full-text and vector rankings fused by reciprocal rank. Works on text alone when embeddings are unavailable.</summary>
public sealed class SearchKnowledgeHandler(IKnowledgeStore store, ITextEmbedder embedder)
{
    public async Task<Result<KnowledgeSearchResponse>> Handle(KnowledgeSearchRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return KnowledgeErrors.QueryRequired;
        }

        float[]? vector = null;
        try
        {
            var embedded = await embedder.EmbedAsync([request.Query], cancellationToken);
            if (embedded.IsSuccess && embedded.Value.Vectors.Count == 1)
            {
                vector = embedded.Value.Vectors[0];
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Embedding is an improvement, not a requirement: fall back to full-text recall.
        }

        var hits = await store.SearchAsync(request.Query, vector, Math.Clamp(request.Top, 1, 50), cancellationToken);
        return new KnowledgeSearchResponse(hits);
    }
}

public sealed class ReportQueriesHandler(IKnowledgeStore store)
{
    public async Task<Result<ArchivedReport>> GetAsync(Guid runId, CancellationToken cancellationToken) =>
        await store.GetReportAsync(runId, cancellationToken) is { } report ? report : KnowledgeErrors.ReportNotFound;

    public async Task<Result<IReadOnlyList<ReportSummary>>> ListAsync(int limit, CancellationToken cancellationToken) =>
        Result.Success(await store.ListReportsAsync(Math.Clamp(limit, 1, 200), cancellationToken));
}

/// <summary>Embeds findings archived without a vector. Run by a background job; a failure leaves them for the next pass.</summary>
public sealed class EmbedPendingFindingsHandler(IKnowledgeStore store, ITextEmbedder embedder)
{
    public async Task<Result<int>> Handle(int batchSize, CancellationToken cancellationToken)
    {
        var pending = await store.PendingEmbeddingsAsync(batchSize, cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var embedded = await embedder.EmbedAsync(pending.Select(p => p.Text).ToList(), cancellationToken);
        if (embedded.IsFailure)
        {
            return embedded.Error;
        }

        await store.SaveEmbeddingsAsync(pending.Select((p, i) => (p.FindingId, embedded.Value.Vectors[i])).ToList(), embedded.Value.Model, cancellationToken);
        return pending.Count;
    }
}
