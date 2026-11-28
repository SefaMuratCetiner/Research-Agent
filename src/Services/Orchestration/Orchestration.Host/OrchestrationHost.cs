using Npgsql;
using Orchestration.Adapters;
using Orchestration.Application.Common;
using Orchestration.Application;
using Orchestration.Domain.Common;
using Orchestration.EntryPoints.RecordStepCompleted;
using Orchestration.EntryPoints.RecordStepFailed;
using Orchestration.EntryPoints.RecordStepStarted;
using Orchestration.EntryPoints.RecoverExpiredLeases;
using Orchestration.EntryPoints;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Messaging;
using ResearchAgent.Persistence;
using ResearchAgent.ServiceDefaults;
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

        services.AddScoped<IResearchRunRepository, ResearchRunRepository>();
        services.AddScoped<IRunEventLog, RunEventLog>();
        services.AddSingleton<IRunQueries, RunQueries>();
        services.AddSingleton<RunEventSignal>();
        services.AddSingleton<IRunEventSignal>(sp => sp.GetRequiredService<RunEventSignal>());
        services.AddHostedService(sp => sp.GetRequiredService<RunEventSignal>());
        services.AddEndpoints(EntryPointsModule.Assembly);
        services.AddMessageHandler<AgentStepCompletedV1, AgentStepCompletedConsumer>();
        services.AddMessageHandler<AgentStepFailedV1, AgentStepFailedConsumer>();
        services.AddMessageHandler<AgentStepStartedV1, AgentStepStartedConsumer>();
        services.AddSingleton(leaseRecovery);
        services.AddSingleton<LeaseRecoveryJob>();
        services.AddHostedService(sp => sp.GetRequiredService<LeaseRecoveryJob>());
        services.AddProblemDetailsDefaults();
        services.AddOpenApi();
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
