using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using Orchestration.Adapters;
using Orchestration.Application;
using Orchestration.Domain;
using Orchestration.EntryPoints;
using Orchestration.EntryPoints.Http;
using Orchestration.EntryPoints.Jobs;
using ResearchAgent.Application.Abstractions;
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

        services.AddScoped<Sender>();
        services.AddScoped<ISender>(sp => sp.GetRequiredService<Sender>());
        services.AddScoped<IPublisher>(sp => sp.GetRequiredService<Sender>());
        foreach (var (service, implementation) in ApplicationModule.Handlers())
        {
            services.AddScoped(service, implementation);
        }

        foreach (var behavior in ApplicationModule.OpenBehaviors())
        {
            services.AddScoped(typeof(IPipelineBehavior<,>), behavior);
        }

        services.AddOrchestrationAdapters();
        services.AddOrchestrationEntryPoints(leaseRecovery);

        services.AddProblemDetailsDefaults();
        services.AddOpenApi();
        services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"]);
        services.AddOpenTelemetry().WithTracing(t => t.AddSource("Orchestration"));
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

internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException ex)
        {
            return HealthCheckResult.Unhealthy("Postgres is unreachable.", ex);
        }
    }
}
