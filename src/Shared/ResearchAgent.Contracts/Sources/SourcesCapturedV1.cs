using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Sources;

public sealed record SourcesCapturedV1(
    Guid SnapshotId, string Url, string Title, string ContentHash, DateTimeOffset RetrievedAt, Guid? RunId)
    : IIntegrationMessage;
