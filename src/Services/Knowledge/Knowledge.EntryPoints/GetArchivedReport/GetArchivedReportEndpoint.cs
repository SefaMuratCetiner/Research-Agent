using Knowledge.Application.GetArchivedReport;
using Knowledge.EntryPoints.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints.GetArchivedReport;

/// <summary>GET /reports/{runId}: one archived report.</summary>
public sealed class GetArchivedReportEndpoint : IEndpoint<ReportsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/{runId:guid}", async (Guid runId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetArchivedReportQuery(runId), ct)).ToHttp(r => TypedResults.Ok(r)));
}
