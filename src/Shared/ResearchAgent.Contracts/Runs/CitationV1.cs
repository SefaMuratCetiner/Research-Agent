namespace ResearchAgent.Contracts.Runs;

public sealed record CitationV1(
    Guid FindingId, string Url, string Title, DateTimeOffset RetrievedAt, string ContentHash, string Quote,
    Guid SnapshotId, int StartOffset, int EndOffset);
