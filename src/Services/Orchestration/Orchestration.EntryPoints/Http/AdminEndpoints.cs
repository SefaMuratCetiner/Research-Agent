using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Messaging;

namespace Orchestration.EntryPoints.Http;

public sealed record ReplayResult(int Replayed);

public static class AdminEndpoints
{
    /// <summary>Operator endpoints. The API gateway in front decides who may call them.</summary>
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/admin/dead-letters/replay", async (int? max, DeadLetterReplayer replayer, CancellationToken cancellationToken) =>
            TypedResults.Ok(new ReplayResult(await replayer.ReplayAsync(Math.Clamp(max ?? 100, 1, 1000), cancellationToken))))
            .WithTags("Admin");
        return app;
    }
}
