using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.GetSnapshot;

public sealed record GetSnapshotQuery(Guid SnapshotId) : IQuery<SnapshotResponse>;
