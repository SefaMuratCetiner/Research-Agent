using System.Text.Json;
using ResearchAgent.Web;
using Telemetry.Application;

namespace Telemetry.Host;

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
