namespace ResearchAgent.Contracts.Runs;

/// <summary>A claim with an exact quote located in a stored snapshot.</summary>
public sealed record FindingV1(
    Guid FindingId,
    string Claim,
    string Quote,
    Guid SnapshotId,
    int StartOffset,
    int EndOffset,
    string Url,
    string Title,
    DateTimeOffset RetrievedAt,
    string ContentHash,
    string ExtractedByProvider);
