using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application;

/// <summary>The Sources service, as the roles need it: search, capture a page, and find or check a quote in it.</summary>
public interface ISourceGateway
{
    /// <summary>Web search. <paramref name="callKey"/> makes a repeated search in a resumed step free.</summary>
    Task<Result<SearchResponse>> SearchAsync(string callKey, string query, int maxResults, Guid runId, CancellationToken cancellationToken);

    /// <summary>Fetches the page and stores an immutable snapshot of its text. One snapshot per URL per run.</summary>
    Task<Result<SnapshotResponse>> CaptureAsync(string url, Guid runId, CancellationToken cancellationToken);

    /// <summary>Finds where the quote occurs in the snapshot text.</summary>
    Task<Result<QuoteMatchResponse>> LocateQuoteAsync(Guid snapshotId, string quote, CancellationToken cancellationToken);

    /// <summary>Checks that the snapshot text at the offsets is the quote.</summary>
    Task<Result<QuoteMatchResponse>> MatchQuoteAsync(Guid snapshotId, string quote, int startOffset, int endOffset, CancellationToken cancellationToken);
}

/// <summary>Earlier verified findings. They never go stale, so the planner may reuse any of them.</summary>
public interface IKnowledgeGateway
{
    Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken);
}
