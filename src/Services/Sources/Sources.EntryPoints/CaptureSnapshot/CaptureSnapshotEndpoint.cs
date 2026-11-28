using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Web;
using Sources.Application.CaptureSnapshot;
using Sources.EntryPoints.Common;

namespace Sources.EntryPoints.CaptureSnapshot;

/// <summary>POST /snapshots: fetch a page and keep its text.</summary>
public sealed class CaptureSnapshotEndpoint : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/", async (CaptureSnapshotRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CaptureSnapshotCommand(request.Url, request.RunId), ct)).ToHttp(r => TypedResults.Ok(r)));
}
