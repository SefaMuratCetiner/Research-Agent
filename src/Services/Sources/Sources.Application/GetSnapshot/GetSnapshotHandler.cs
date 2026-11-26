using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.Shared;

namespace Sources.Application.GetSnapshot;

public sealed class GetSnapshotHandler(ISnapshotStore snapshots) : IQueryHandler<GetSnapshotQuery, SnapshotResponse>
{
    public async Task<Result<SnapshotResponse>> Handle(GetSnapshotQuery request, CancellationToken cancellationToken) =>
        await snapshots.GetAsync(request.SnapshotId, cancellationToken) is { } s ? SnapshotText.ToResponse(s) : SourcesErrors.SnapshotNotFound;
}
