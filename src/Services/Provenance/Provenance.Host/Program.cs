using Npgsql;
using Provenance.Adapters;
using Provenance.Application;
using Provenance.Application.Common;
using Provenance.EntryPoints;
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
builder.Services.AddProvenanceAdapters();
builder.Services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
builder.Services.AddProvenanceEntryPoints();
builder.Services.AddProblemDetailsDefaults();

var app = builder.Build();
await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, CancellationToken.None);
app.UseProblemDetailsDefaults();
app.MapDefaultEndpoints();
app.MapEndpoints();
await app.RunAsync();

public partial class Program;
