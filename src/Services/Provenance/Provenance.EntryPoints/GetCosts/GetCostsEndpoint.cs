using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Provenance.Application.GetCosts;
using Provenance.EntryPoints.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Provenance.EntryPoints.GetCosts;

/// <summary>GET /provenance/costs: spend over a period, the last 30 days by default.</summary>
public sealed class GetCostsEndpoint : IEndpoint<ProvenanceGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/costs", async (DateTimeOffset? from, DateTimeOffset? to, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCostsQuery(from, to), ct)).ToHttp(r => TypedResults.Ok(r)));
}
