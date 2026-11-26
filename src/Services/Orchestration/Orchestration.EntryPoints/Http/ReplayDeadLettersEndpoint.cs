using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.Http;

public sealed record ReplayResult(int Replayed);

/// <summary>POST /admin/dead-letters/replay. Operator endpoint; the API gateway in front decides who may call it.</summary>
public sealed class ReplayDeadLettersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/dead-letters/replay", async (int? max, DeadLetterReplayer replayer, CancellationToken cancellationToken) =>
            TypedResults.Ok(new ReplayResult(await replayer.ReplayAsync(Math.Clamp(max ?? 100, 1, 1000), cancellationToken))))
            .WithTags("Admin");
}
