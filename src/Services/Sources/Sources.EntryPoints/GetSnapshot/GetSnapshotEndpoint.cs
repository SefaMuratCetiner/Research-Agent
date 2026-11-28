using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;
using Sources.Application.GetSnapshot;
using Sources.EntryPoints.Common;

namespace Sources.EntryPoints.GetSnapshot;

/// <summary>GET /snapshots/{id}.</summary>
public sealed class GetSnapshotEndpoint : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetSnapshotQuery(id), ct)).ToHttp(r => TypedResults.Ok(r)));
}
