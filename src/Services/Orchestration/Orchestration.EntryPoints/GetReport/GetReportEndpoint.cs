using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.GetReport;
using Orchestration.EntryPoints.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.GetReport;

/// <summary>GET /research-runs/{runId}/report: the structured JSON report once the run has one.</summary>
public sealed class GetReportEndpoint : IEndpoint<ResearchRunsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/{runId:guid}/report", Handle).Produces(StatusCodes.Status200OK, contentType: "application/json");

    internal static async Task<IResult> Handle(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new GetReportQuery(runId), cancellationToken))
            .ToHttp(view => TypedResults.Text(view.ReportJson, "application/json"));
}
