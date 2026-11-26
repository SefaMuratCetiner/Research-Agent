using System.Text.Json;
using ResearchAgent.Web;
using Telemetry.Application;

namespace Telemetry.Host;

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
