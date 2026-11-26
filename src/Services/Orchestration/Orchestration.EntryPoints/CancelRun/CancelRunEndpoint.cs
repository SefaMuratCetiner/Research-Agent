using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.CancelRun;
using Orchestration.EntryPoints.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.CancelRun;

/// <summary>POST /research-runs/{runId}/cancel.</summary>
public sealed class CancelRunEndpoint : IEndpoint<ResearchRunsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/{runId:guid}/cancel", Handle).Produces(StatusCodes.Status202Accepted);

    internal static async Task<IResult> Handle(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new CancelRunCommand(runId), cancellationToken)).ToHttp(() => TypedResults.Accepted($"/research-runs/{runId}"));
}
