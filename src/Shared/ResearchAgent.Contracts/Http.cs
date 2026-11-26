namespace ResearchAgent.Contracts.Http;

// Internal HTTP contracts between services. Each service maps them to its own use-case types.

public sealed record SearchRequest(string Query, int MaxResults, Guid? RunId);
public sealed record SearchResultItem(string Url, string Title, string Snippet, double Score);
public sealed record SearchResponse(IReadOnlyList<SearchResultItem> Results, int SearchesBilled);

public sealed record CaptureSnapshotRequest(string Url, Guid? RunId);
public sealed record SnapshotResponse(
    Guid SnapshotId, string Url, string Title, string Text, string ContentHash, DateTimeOffset RetrievedAt);

public sealed record QuoteMatchRequest(string Quote, int StartOffset, int EndOffset);
public sealed record QuoteMatchResponse(bool Matched, int StartOffset, int EndOffset);

public sealed record KnowledgeSearchRequest(string Query, int Top);
public sealed record KnowledgeSearchResponse(IReadOnlyList<KnowledgeHit> Hits);
public sealed record KnowledgeHit(FindingV1 Finding, Guid RunId, double Score);

public sealed record QuoteLocateRequest(string Quote);
