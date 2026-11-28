using Knowledge.Adapters;
using Knowledge.Application.Common;
using Knowledge.Application;
using Knowledge.EntryPoints.ArchiveRun;
using Knowledge.EntryPoints.EmbedPendingFindings;
using Knowledge.EntryPoints;
using Npgsql;
using ResearchAgent.Ai.Common;
using ResearchAgent.Ai;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

namespace Knowledge.Host;

public static class KnowledgeHost
{
    public const string ServiceName = "knowledge";
    public const string DatabaseName = "knowledge-db";

    /// <summary>Must match the vector column in the first migration.</summary>
    public const int EmbeddingDimensions = 1536;

    public static WebApplicationBuilder ConfigureKnowledge(this WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();
        var configuration = builder.Configuration;
        var services = builder.Services;

        var dimensions = configuration.GetValue($"{AiOptions.SectionName}:Embedding:Dimensions", EmbeddingDimensions);
        if (dimensions != EmbeddingDimensions)
        {
            throw new InvalidOperationException($"Invalid configuration: Ai:Embedding:Dimensions must be {EmbeddingDimensions} to match the store.");
        }

        // Expected failures: each code carries its catalog's prefix and is unique in this host.
        IErrorCatalog[] errorCatalogs = [new KnowledgeErrors()];
        ErrorCatalog.EnsureValid(errorCatalogs);
        foreach (var catalog in errorCatalogs)
        {
            services.AddSingleton(catalog);
        }

        services.AddPostgresPersistence(
            configuration.GetConnectionString(DatabaseName) ?? throw new InvalidOperationException($"Connection string '{DatabaseName}' is missing."),
            AdaptersModule.ConfigureDataSource);
        services.AddRabbitMessaging(messaging =>
        {
            configuration.GetSection(MessagingOptions.SectionName).Bind(messaging);
            messaging.ConnectionString = configuration.GetConnectionString("rabbitmq") ?? messaging.ConnectionString;
            messaging.ServiceName = ServiceName;
        });
        services.AddAiEmbeddings(configuration);
        services.AddScoped<IKnowledgeStore, KnowledgeStore>();
        services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
        services.AddMessageHandler<ResearchRunCompletedV1, ResearchRunCompletedConsumer>();
        services.AddHostedService<EmbeddingJob>();
        services.AddEndpoints(EntryPointsModule.Assembly);
        services.AddProblemDetailsDefaults();
        return builder;
    }

    public static async Task<WebApplication> StartKnowledgeAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        var dataSource = app.Services.GetRequiredService<NpgsqlDataSource>();
        await MigrationRunner.MigrateAsync(dataSource, AdaptersModule.MigrationsAssembly, cancellationToken);

        // The first migration may have just created the vector extension; connections must learn the new type.
        await dataSource.ReloadTypesAsync(cancellationToken);
        app.UseProblemDetailsDefaults();
        app.MapDefaultEndpoints();
        app.MapEndpoints();
        return app;
    }
}
