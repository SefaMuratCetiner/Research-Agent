using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Contracts.Http;
using ResearchAgent.Web;
using Sources.Application.Features;

namespace Sources.EntryPoints;

public static class SourcesEndpoints
{
    public static IServiceCollection AddSourcesFeatures(this IServiceCollection services)
    {
        services.AddScoped<SearchWebHandler>();
        services.AddScoped<CaptureSnapshotHandler>();
        services.AddScoped<SnapshotQueriesHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapSourcesEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/search", async (SearchRequest request, SearchWebHandler handler, CancellationToken ct) =>
            (await handler.Handle(request, ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Search");

        var snapshots = app.MapGroup("/snapshots").WithTags("Snapshots");
        snapshots.MapPost("/", async (CaptureSnapshotRequest request, CaptureSnapshotHandler handler, CancellationToken ct) =>
            (await handler.Handle(request, ct)).ToHttp(r => TypedResults.Ok(r)));
        snapshots.MapGet("/{id:guid}", async (Guid id, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.GetAsync(id, ct)).ToHttp(r => TypedResults.Ok(r)));
        snapshots.MapPost("/{id:guid}/locate", async (Guid id, QuoteLocateRequest request, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.LocateAsync(id, request, ct)).ToHttp(r => TypedResults.Ok(r)));
        snapshots.MapPost("/{id:guid}/match", async (Guid id, QuoteMatchRequest request, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.MatchAsync(id, request, ct)).ToHttp(r => TypedResults.Ok(r)));
        return app;
    }
}
