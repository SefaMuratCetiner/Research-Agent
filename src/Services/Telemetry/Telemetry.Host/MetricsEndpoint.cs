using ResearchAgent.Web;

namespace Telemetry.Host;

/// <summary>POST /v1/metrics: metrics are not stored here; accepted so a shared collector pipeline does not retry.</summary>
public sealed class MetricsEndpoint : IEndpoint<OtlpGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app.MapPost("/metrics", () => Results.Json(new { }));
}
