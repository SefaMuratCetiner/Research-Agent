using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.Abstractions;
using Orchestration.Application.Features.GetRunStatus;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.Http;

/// <summary>GET /research-runs/{runId}: status, steps and spend.</summary>
public sealed class GetRunStatusEndpoint : IEndpoint<ResearchRunsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/{runId:guid}", Handle).Produces<RunStatusView>();

    internal static async Task<IResult> Handle(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new GetRunStatusQuery(runId), cancellationToken)).ToHttp(view => TypedResults.Ok(view));
}
