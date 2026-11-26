using Npgsql;
using Orchestration.Adapters;
using Orchestration.Application;
using Orchestration.Application.Shared;
using Orchestration.Domain.Shared;
using Orchestration.EntryPoints;
using Orchestration.EntryPoints.RecoverExpiredLeases;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;
using ResearchAgent.Web;

namespace Orchestration.Host;

/// <summary>Wiring for the Orchestration service, shared by Program and the integration tests.</summary>
public static class OrchestrationHost
{
    public const string ServiceName = "orchestration";
    public const string DatabaseName = "orchestration-db";

    public static WebApplicationBuilder ConfigureOrchestration(this WebApplicationBuilder builder)
    {
        builder.AddServiceDefaults();
        var configuration = builder.Configuration;

        // Typed configuration, checked now so a bad value stops the host before it takes traffic.
        var options = configuration.GetSection(OrchestrationOptions.SectionName).Get<OrchestrationOptions>() ?? new OrchestrationOptions();
        var problems = options.Validate().ToList();
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Invalid configuration: " + string.Join(" ", problems));
        }

        var leaseRecovery = configuration.GetSection(LeaseRecoveryOptions.SectionName).Get<LeaseRecoveryOptions>() ?? new LeaseRecoveryOptions();
        if (leaseRecovery.IntervalSeconds is < 1 or > 3600 || leaseRecovery.BatchSize is < 1 or > 1000)
        {
            throw new InvalidOperationException("Invalid configuration: Orchestration:LeaseRecovery is out of range.");
        }

        // Expected failures: each code carries its catalog's prefix and is unique in this host.
        IErrorCatalog[] errorCatalogs = [new OrchestrationErrors()];
        ErrorCatalog.EnsureValid(errorCatalogs);

        var services = builder.Services;
        foreach (var catalog in errorCatalogs)
        {
            services.AddSingleton(catalog);
        }

        services.AddSingleton(options);
        services.AddSingleton(options.ToPolicies());
        services.AddPostgresPersistence(configuration.GetConnectionString(DatabaseName)
            ?? throw new InvalidOperationException($"Connection string '{DatabaseName}' is missing."));
        services.AddRabbitMessaging(messaging =>
        {
            configuration.GetSection(MessagingOptions.SectionName).Bind(messaging);
            messaging.ConnectionString = configuration.GetConnectionString("rabbitmq") ?? messaging.ConnectionString;
            messaging.ServiceName = ServiceName;
        });

        services.AddUseCases(typeof(ApplicationModule).Assembly, ApplicationModule.UseCases);
        foreach (var (service, implementation) in ApplicationModule.ScopedServices())
        {
            services.AddScoped(service, implementation);
        }

        services.AddOrchestrationAdapters();
        services.AddOrchestrationEntryPoints(leaseRecovery);

        services.AddProblemDetailsDefaults();
        services.AddOpenApi();
        services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"]);
        return builder;
    }

    public static async Task<WebApplication> StartOrchestrationAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        await MigrationRunner.MigrateAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), AdaptersModule.MigrationsAssembly, cancellationToken);
        app.UseProblemDetailsDefaults();
        app.MapOpenApi();
        app.MapDefaultEndpoints();
        app.MapEndpoints();
        return app;
    }
}
