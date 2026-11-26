using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.CaptureSnapshot;

public sealed record CaptureSnapshotCommand(string? Url, Guid? RunId) : ICommand<SnapshotResponse>;
