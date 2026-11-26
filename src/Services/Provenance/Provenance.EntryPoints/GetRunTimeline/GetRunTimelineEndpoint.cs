using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Provenance.Application.GetRunTimeline;
using Provenance.EntryPoints.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Provenance.EntryPoints.GetRunTimeline;

/// <summary>GET /provenance/runs/{runId}/timeline.</summary>
public sealed class GetRunTimelineEndpoint : IEndpoint<ProvenanceGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/runs/{runId:guid}/timeline", async (Guid runId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetRunTimelineQuery(runId), ct)).ToHttp(r => TypedResults.Ok(r)));
}
