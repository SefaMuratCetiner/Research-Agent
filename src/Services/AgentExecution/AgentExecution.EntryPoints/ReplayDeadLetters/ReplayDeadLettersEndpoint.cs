using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Messaging;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

namespace AgentExecution.EntryPoints.ReplayDeadLetters;

/// <summary>
/// POST /admin/dead-letters/replay: moves this service's dead letters back to its queue and audits who did it.
/// Operator endpoint; the API gateway in front decides who may call it.
/// </summary>
public sealed class ReplayDeadLettersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/dead-letters/replay", async (
                int? max, DeadLetterReplayer replayer, IOutbox outbox, IUnitOfWork unitOfWork, ICurrentCaller caller, IClock clock,
                CancellationToken cancellationToken) =>
            TypedResults.Ok(await replayer.ReplayAndRecordAsync(Math.Clamp(max ?? 100, 1, 1000), outbox, unitOfWork, caller, clock, cancellationToken)))
            .WithTags("Admin");
}
