namespace ResearchAgent.Contracts.Sources;

public sealed record SnapshotResponse(
    Guid SnapshotId, string Url, string Title, string Text, string ContentHash, DateTimeOffset RetrievedAt);
