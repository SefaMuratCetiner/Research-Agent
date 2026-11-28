using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.StartResearchRun;
using Orchestration.EntryPoints.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.StartResearchRun;

/// <summary>POST /research-runs: starts a run, or returns the existing one for a repeated Idempotency-Key.</summary>
public sealed class StartResearchRunEndpoint : IEndpoint<ResearchRunsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/", Handle)
            .Produces<StartResearchRunAccepted>(StatusCodes.Status202Accepted)
            .Produces<StartResearchRunAccepted>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> Handle(
        StartResearchRunBody body,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ISender sender,
        CancellationToken cancellationToken)
    {
        // The run itself rejects an empty question (orchestration.question_required), so no rule is repeated here.
        var result = await sender.Send(new StartResearchRunCommand(body.Question ?? string.Empty, body.BudgetUsd, idempotencyKey), cancellationToken);
        return result.ToHttp(started =>
        {
            var location = $"/research-runs/{started.RunId}";
            var payload = new StartResearchRunAccepted(started.RunId, location, location + "/events", location + "/report");
            return started.Created ? TypedResults.Accepted(location, payload) : TypedResults.Ok(payload);
        });
    }
}
