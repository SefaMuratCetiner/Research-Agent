using Knowledge.Application.ListReports;
using Knowledge.EntryPoints.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints.ListReports;

/// <summary>GET /reports: the newest archived reports.</summary>
public sealed class ListReportsEndpoint : IEndpoint<ReportsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/", async (int? limit, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListReportsQuery(limit ?? 50), ct)).ToHttp(r => TypedResults.Ok(r)));
}
