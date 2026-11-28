using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ResearchAgent.ServiceDefaults;

/// <summary>
/// Defaults every service shares: OpenTelemetry traces, metrics and logs over OTLP, health checks, service discovery,
/// and the standard resilience handler (timeouts, retries with jitter, circuit breaker) on every HttpClient.
/// </summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>Readiness: every check, including Postgres and RabbitMQ.</summary>
    public const string ReadinessPath = "/health/ready";

    /// <summary>Liveness: only the process itself.</summary>
    public const string LivenessPath = "/health/live";

    /// <summary>OTLP/HTTP base address of the OpenTelemetry Collector, set by the AppHost.</summary>
    public const string CollectorEndpointKey = "TELEMETRY_COLLECTOR_ENDPOINT";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();
        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });
        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddAttributes(new Dictionary<string, object>
            {
                ["service.version"] = typeof(ServiceDefaultsExtensions).Assembly.GetName().Version?.ToString() ?? "0.0.0",
                ["deployment.environment.name"] = builder.Environment.EnvironmentName.ToLowerInvariant(),
            }))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddMeter("System.Runtime")
                .AddMeter("Npgsql"))
            .WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new AlwaysOnSampler()))
                .AddSource(builder.Environment.ApplicationName)
                .AddSource("ResearchAgent.Messaging")
                .AddSource("Npgsql")
                .AddAspNetCoreInstrumentation(o => o.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation());

        var dashboard = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var collector = builder.Configuration[CollectorEndpointKey];
        if (string.IsNullOrWhiteSpace(collector))
        {
            if (!string.IsNullOrWhiteSpace(dashboard))
            {
                builder.Services.AddOpenTelemetry().UseOtlpExporter();
            }

            return builder;
        }

        // Two destinations: the Aspire dashboard (from the standard OTEL_* variables) and the collector, which
        // ships logs to Elasticsearch and request/error records to the telemetry ingest service.
        var collectorUri = new Uri(collector.TrimEnd('/') + "/");
        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                if (!string.IsNullOrWhiteSpace(dashboard))
                {
                    tracing.AddOtlpExporter();
                }

                tracing.AddOtlpExporter("collector", o =>
                {
                    o.Endpoint = new Uri(collectorUri, "v1/traces");
                    o.Protocol = OtlpExportProtocol.HttpProtobuf;
                });
            })
            .WithMetrics(metrics =>
            {
                if (!string.IsNullOrWhiteSpace(dashboard))
                {
                    metrics.AddOtlpExporter();
                }

                metrics.AddOtlpExporter("collector", o =>
                {
                    o.Endpoint = new Uri(collectorUri, "v1/metrics");
                    o.Protocol = OtlpExportProtocol.HttpProtobuf;
                });
            })
            .WithLogging(logging =>
        {
            if (!string.IsNullOrWhiteSpace(dashboard))
            {
                logging.AddOtlpExporter();
            }

            logging.AddOtlpExporter("collector", o =>
            {
                o.Endpoint = new Uri(collectorUri, "v1/logs");
                o.Protocol = OtlpExportProtocol.HttpProtobuf;
            });
        });

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        return builder;
    }

    /// <summary>
    /// Liveness at /health/live (process only) and readiness at /health/ready (all checks: the service's Postgres and
    /// RabbitMQ, registered by the persistence and messaging packages). Both answer with the status only.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks(ReadinessPath);
        app.MapHealthChecks(LivenessPath, new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") });
        return app;
    }
}
