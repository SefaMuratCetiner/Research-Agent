using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.StartResearchRun;
using Orchestration.EntryPoints.Shared;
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
            .ProducesValidationProblem();

    internal static async Task<IResult> Handle(
        StartResearchRunBody body,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Question))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["question"] = ["The question is required."] });
        }

        var result = await sender.Send(new StartResearchRunCommand(body.Question, body.BudgetUsd, idempotencyKey), cancellationToken);
        return result.ToHttp(started =>
        {
            var location = $"/research-runs/{started.RunId}";
            var payload = new StartResearchRunAccepted(started.RunId, location, location + "/events", location + "/report");
            return started.Created ? TypedResults.Accepted(location, payload) : TypedResults.Ok(payload);
        });
    }
}
