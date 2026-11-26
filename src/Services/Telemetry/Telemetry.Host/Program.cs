using System.Text.Json;
using Npgsql;
using ResearchAgent.Persistence;
using Telemetry.Adapters;
using Telemetry.Application;

const string databaseName = "telemetry-db";

var builder = WebApplication.CreateBuilder(args);

// No OTLP export from this service itself: it would feed its own spans back through the collector in a loop.
builder.AddDefaultHealthChecks();
var connectionString = builder.Configuration.GetConnectionString(databaseName)
    ?? throw new InvalidOperationException($"Connection string '{databaseName}' is missing.");
DapperSetup.Configure();
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<ITelemetryStore, TelemetryStore>();

var app = builder.Build();
await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, CancellationToken.None);
app.MapDefaultEndpoints();

app.MapPost("/v1/traces", async (HttpRequest request, ITelemetryStore store, CancellationToken ct) =>
{
    if (!IsJson(request))
    {
        return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
    }

    using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
    var (exchanges, errors) = OtlpParser.ParseTraces(document.RootElement);
    await store.SaveAsync(exchanges, errors, ct);
    return Results.Json(new { });
});

app.MapPost("/v1/logs", async (HttpRequest request, ITelemetryStore store, CancellationToken ct) =>
{
    if (!IsJson(request))
    {
        return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
    }

    using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
    await store.SaveAsync([], OtlpParser.ParseLogs(document.RootElement), ct);
    return Results.Json(new { });
});

// Metrics are not stored here; accept them so a shared collector pipeline does not retry.
app.MapPost("/v1/metrics", () => Results.Json(new { }));

await app.RunAsync();

static bool IsJson(HttpRequest request) =>
    request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ?? false;

public partial class Program;
