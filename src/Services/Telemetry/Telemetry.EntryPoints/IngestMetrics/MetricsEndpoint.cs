using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Web;
using Telemetry.EntryPoints.Common;

namespace Telemetry.EntryPoints.IngestMetrics;

/// <summary>POST /v1/metrics: metrics are not stored here; accepted so a shared collector pipeline does not retry.</summary>
public sealed class MetricsEndpoint : IEndpoint<OtlpGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app.MapPost("/metrics", () => Results.Json(new { }));
}
