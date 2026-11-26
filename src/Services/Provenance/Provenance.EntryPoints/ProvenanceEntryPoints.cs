using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Provenance.Application;
using ResearchAgent.Contracts;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Provenance.EntryPoints;

public static class ProvenanceEntryPoints
{
    /// <summary>Every event that matters for audit: run lifecycle, step results, captured sources and each priced call.</summary>
    public static IServiceCollection AddProvenanceEntryPoints(this IServiceCollection services) => services
        .AddEndpoints(typeof(ProvenanceEntryPoints).Assembly)
        .AddMessageHandler<ResearchRunStartedV1, LedgerRecorder<ResearchRunStartedV1>>()
        .AddMessageHandler<ResearchRunCompletedV1, LedgerRecorder<ResearchRunCompletedV1>>()
        .AddMessageHandler<AgentStepCompletedV1, LedgerRecorder<AgentStepCompletedV1>>()
        .AddMessageHandler<AgentStepFailedV1, LedgerRecorder<AgentStepFailedV1>>()
        .AddMessageHandler<SourcesCapturedV1, LedgerRecorder<SourcesCapturedV1>>()
        .AddMessageHandler<TokenUsageRecordedV1, LedgerRecorder<TokenUsageRecordedV1>>();
}

/// <summary>The audit trail of runs: what happened, in order, and what it cost.</summary>
public sealed class ProvenanceGroup : IEndpointGroup
{
    public string Prefix => "/provenance";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Provenance");
}

/// <summary>GET /provenance/runs/{runId}/timeline and /costs.</summary>
public sealed class RunLedgerEndpoints : IEndpoint<ProvenanceGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/runs/{runId:guid}/timeline", async (Guid runId, ILedger ledger, CancellationToken ct) =>
            TypedResults.Ok(await ledger.TimelineAsync(runId, ct)));
        app.MapGet("/runs/{runId:guid}/costs", async (Guid runId, ILedger ledger, CancellationToken ct) =>
            TypedResults.Ok(await ledger.CostsAsync(runId, ct)));
    }
}

/// <summary>GET /provenance/costs: spend over a period, the last 30 days by default.</summary>
public sealed class CostsEndpoint : IEndpoint<ProvenanceGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/costs", async Task<IResult> (DateTimeOffset? from, DateTimeOffset? to, ILedger ledger, TimeProvider time, CancellationToken ct) =>
        {
            var end = to ?? time.GetUtcNow();
            var start = from ?? end.AddDays(-30);
            return start >= end
                ? TypedResults.Problem(statusCode: 400, title: "'from' must be before 'to'.")
                : TypedResults.Ok(await ledger.CostsBetweenAsync(start, end, ct));
        });
}
