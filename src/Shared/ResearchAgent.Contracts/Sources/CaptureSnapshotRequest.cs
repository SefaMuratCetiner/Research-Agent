namespace ResearchAgent.Contracts.Sources;

public sealed record CaptureSnapshotRequest(string Url, Guid? RunId);
