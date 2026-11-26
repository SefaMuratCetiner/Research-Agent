using System.Text.Json;
using ResearchAgent.Web;
using Telemetry.Application;

namespace Telemetry.Host;

/// <summary>The OTLP/HTTP JSON receiver paths.</summary>
public sealed class OtlpGroup : IEndpointGroup
{
    public string Prefix => "/v1";
}

/// <summary>POST /v1/traces: stores the model exchanges and errors found in the spans.</summary>
public sealed class TracesEndpoint : IEndpoint<OtlpGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/traces", async (HttpRequest request, ITelemetryStore store, CancellationToken ct) =>
        {
            if (!Otlp.IsJson(request))
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            var (exchanges, errors) = OtlpParser.ParseTraces(document.RootElement);
            await store.SaveAsync(exchanges, errors, ct);
            return Results.Json(new { });
        });
}

/// <summary>POST /v1/logs: stores error log records.</summary>
public sealed class LogsEndpoint : IEndpoint<OtlpGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/logs", async (HttpRequest request, ITelemetryStore store, CancellationToken ct) =>
        {
            if (!Otlp.IsJson(request))
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            await store.SaveAsync([], OtlpParser.ParseLogs(document.RootElement), ct);
            return Results.Json(new { });
        });
}

/// <summary>POST /v1/metrics: metrics are not stored here; accepted so a shared collector pipeline does not retry.</summary>
public sealed class MetricsEndpoint : IEndpoint<OtlpGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app.MapPost("/metrics", () => Results.Json(new { }));
}

internal static class Otlp
{
    public static bool IsJson(HttpRequest request) =>
        request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ?? false;
}
