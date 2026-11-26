using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Provenance.Application;
using ResearchAgent.Contracts;
using ResearchAgent.Messaging;

namespace Provenance.EntryPoints;

public static class ProvenanceEntryPoints
{
    /// <summary>Every event that matters for audit: run lifecycle, step results, captured sources and each priced call.</summary>
    public static IServiceCollection AddProvenanceEntryPoints(this IServiceCollection services) => services
        .AddMessageHandler<ResearchRunStartedV1, LedgerRecorder<ResearchRunStartedV1>>()
        .AddMessageHandler<ResearchRunCompletedV1, LedgerRecorder<ResearchRunCompletedV1>>()
        .AddMessageHandler<AgentStepCompletedV1, LedgerRecorder<AgentStepCompletedV1>>()
        .AddMessageHandler<AgentStepFailedV1, LedgerRecorder<AgentStepFailedV1>>()
        .AddMessageHandler<SourcesCapturedV1, LedgerRecorder<SourcesCapturedV1>>()
        .AddMessageHandler<TokenUsageRecordedV1, LedgerRecorder<TokenUsageRecordedV1>>();

    public static IEndpointRouteBuilder MapProvenanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/provenance").WithTags("Provenance");
        group.MapGet("/runs/{runId:guid}/timeline", async (Guid runId, ILedger ledger, CancellationToken ct) =>
            TypedResults.Ok(await ledger.TimelineAsync(runId, ct)));
        group.MapGet("/runs/{runId:guid}/costs", async (Guid runId, ILedger ledger, CancellationToken ct) =>
            TypedResults.Ok(await ledger.CostsAsync(runId, ct)));
        group.MapGet("/costs", async Task<IResult> (DateTimeOffset? from, DateTimeOffset? to, ILedger ledger, TimeProvider time, CancellationToken ct) =>
        {
            var end = to ?? time.GetUtcNow();
            var start = from ?? end.AddDays(-30);
            return start >= end
                ? TypedResults.Problem(statusCode: 400, title: "'from' must be before 'to'.")
                : TypedResults.Ok(await ledger.CostsBetweenAsync(start, end, ct));
        });
        return app;
    }
}
