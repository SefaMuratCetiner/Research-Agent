using Npgsql;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
using ResearchAgent.Web;
using Telemetry.Adapters;
using Telemetry.Application;
using Telemetry.EntryPoints.Common;

const string databaseName = "telemetry-db";

var builder = WebApplication.CreateBuilder(args);

// No OTLP export from this service itself: it would feed its own spans back through the collector in a loop.
builder.AddDefaultHealthChecks();
var connectionString = builder.Configuration.GetConnectionString(databaseName)
    ?? throw new InvalidOperationException($"Connection string '{databaseName}' is missing.");
DapperSetup.Configure();
builder.Services.AddSingleton(_ =>
{
    var dataSource = new NpgsqlDataSourceBuilder(connectionString);
    dataSource.ConnectionStringBuilder.CommandTimeout = ServiceCollectionExtensions.DefaultCommandTimeoutSeconds;
    dataSource.ConnectionStringBuilder.Timeout = ServiceCollectionExtensions.DefaultConnectTimeoutSeconds;
    return dataSource.Build();
});
builder.Services.AddSingleton<ITelemetryStore, TelemetryStore>();
builder.Services.AddHealthChecks().AddCheck<PostgresHealthCheck>(PostgresHealthCheck.Name, tags: ["ready"], timeout: TimeSpan.FromSeconds(2));
builder.Services.AddEndpoints(typeof(OtlpGroup).Assembly);

var app = builder.Build();
await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, CancellationToken.None);
app.MapDefaultEndpoints();
app.MapEndpoints();

await app.RunAsync();

public partial class Program;
