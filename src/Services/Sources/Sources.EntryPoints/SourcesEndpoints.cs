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
        services.AddEndpoints(typeof(SourcesEndpoints).Assembly);
        return services;
    }
}

/// <summary>POST /search: a web search through the configured provider.</summary>
public sealed class SearchWebEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/search", async (SearchRequest request, SearchWebHandler handler, CancellationToken ct) =>
            (await handler.Handle(request, ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Search");
}

/// <summary>Captured page snapshots that citations point at.</summary>
public sealed class SnapshotsGroup : IEndpointGroup
{
    public string Prefix => "/snapshots";

    public void Configure(RouteGroupBuilder group) => group.WithTags("Snapshots");
}

/// <summary>POST /snapshots: fetch a page and keep its text.</summary>
public sealed class CaptureSnapshotEndpoint : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/", async (CaptureSnapshotRequest request, CaptureSnapshotHandler handler, CancellationToken ct) =>
            (await handler.Handle(request, ct)).ToHttp(r => TypedResults.Ok(r)));
}

/// <summary>GET /snapshots/{id}, and quote lookups against a stored snapshot.</summary>
public sealed class SnapshotQueryEndpoints : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/{id:guid}", async (Guid id, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.GetAsync(id, ct)).ToHttp(r => TypedResults.Ok(r)));
        app.MapPost("/{id:guid}/locate", async (Guid id, QuoteLocateRequest request, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.LocateAsync(id, request, ct)).ToHttp(r => TypedResults.Ok(r)));
        app.MapPost("/{id:guid}/match", async (Guid id, QuoteMatchRequest request, SnapshotQueriesHandler handler, CancellationToken ct) =>
            (await handler.MatchAsync(id, request, ct)).ToHttp(r => TypedResults.Ok(r)));
    }
}
