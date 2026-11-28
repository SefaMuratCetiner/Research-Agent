using Npgsql;
using Provenance.Adapters;
using Provenance.Application.Common;
using Provenance.Application;
using Provenance.EntryPoints.RecordMessage;
using Provenance.EntryPoints;
using ResearchAgent.Contracts.Operations;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Contracts.Usage;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

const string serviceName = "provenance";
const string databaseName = "provenance-db";

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
var configuration = builder.Configuration;

// Expected failures: each code carries its catalog's prefix and is unique in this host.
IErrorCatalog[] errorCatalogs = [new ProvenanceErrors()];
ErrorCatalog.EnsureValid(errorCatalogs);
foreach (var catalog in errorCatalogs)
{
    builder.Services.AddSingleton(catalog);
}

builder.Services.AddPostgresPersistence(configuration.GetConnectionString(databaseName)
    ?? throw new InvalidOperationException($"Connection string '{databaseName}' is missing."));
builder.Services.AddRabbitMessaging(messaging =>
{
    configuration.GetSection(MessagingOptions.SectionName).Bind(messaging);
    messaging.ConnectionString = configuration.GetConnectionString("rabbitmq") ?? messaging.ConnectionString;
    messaging.ServiceName = serviceName;
});
builder.Services.AddScoped<ILedger, PostgresLedger>();
builder.Services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
builder.Services.AddEndpoints(EntryPointsModule.Assembly);
// Every event that matters for audit: run lifecycle, step results, captured sources, each priced call and operator replays.
builder.Services.AddMessageHandler<ResearchRunStartedV1, LedgerConsumer<ResearchRunStartedV1>>();
builder.Services.AddMessageHandler<ResearchRunCompletedV1, LedgerConsumer<ResearchRunCompletedV1>>();
builder.Services.AddMessageHandler<AgentStepCompletedV1, LedgerConsumer<AgentStepCompletedV1>>();
builder.Services.AddMessageHandler<AgentStepFailedV1, LedgerConsumer<AgentStepFailedV1>>();
builder.Services.AddMessageHandler<SourcesCapturedV1, LedgerConsumer<SourcesCapturedV1>>();
builder.Services.AddMessageHandler<TokenUsageRecordedV1, LedgerConsumer<TokenUsageRecordedV1>>();
builder.Services.AddMessageHandler<DeadLettersReplayedV1, LedgerConsumer<DeadLettersReplayedV1>>();
builder.Services.AddProblemDetailsDefaults();

var app = builder.Build();
await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, CancellationToken.None);
app.UseProblemDetailsDefaults();
app.MapDefaultEndpoints();
app.MapEndpoints();
await app.RunAsync();

public partial class Program;
