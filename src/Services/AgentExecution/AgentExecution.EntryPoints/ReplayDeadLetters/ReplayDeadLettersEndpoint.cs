using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.DeadLetters;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace AgentExecution.EntryPoints.ReplayDeadLetters;

/// <summary>
/// POST /admin/dead-letters/replay: moves this service's dead letters back to its queue and audits who did it.
/// Operator endpoint; the API gateway in front decides who may call it.
/// </summary>
public sealed class ReplayDeadLettersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/dead-letters/replay", async (int? max, ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(new ReplayDeadLettersCommand(max), cancellationToken)).ToHttp(r => TypedResults.Ok(r)))
            .WithTags("Admin");
}
