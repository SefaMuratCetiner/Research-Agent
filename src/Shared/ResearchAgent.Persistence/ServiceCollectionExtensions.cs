using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using ResearchAgent.Application.Abstractions.Callers;
using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Persistence;

public static class ServiceCollectionExtensions
{
    /// <summary>Default time one SQL command may run before Npgsql cancels it. Npgsql's own default is also 30 s, set here on purpose.</summary>
    public const int DefaultCommandTimeoutSeconds = 30;

    /// <summary>Default time to open a connection.</summary>
    public const int DefaultConnectTimeoutSeconds = 10;

    /// <summary>
    /// Registers the data source, the scoped unit of work and the ports it implements. The command and connect timeouts
    /// are set explicitly on the data source, so every Dapper call has one without passing it.
    /// </summary>
    public static IServiceCollection AddPostgresPersistence(
        this IServiceCollection services,
        string connectionString,
        Action<NpgsqlDataSourceBuilder>? configureDataSource = null,
        int commandTimeoutSeconds = DefaultCommandTimeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(commandTimeoutSeconds, 1);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("A Postgres connection string is required.");
        }

        DapperSetup.Configure();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddSingleton<IIdGenerator, UuidV7Generator>();
        services.AddSingleton(_ =>
        {
            var builder = new NpgsqlDataSourceBuilder(connectionString);
            builder.ConnectionStringBuilder.CommandTimeout = commandTimeoutSeconds;
            builder.ConnectionStringBuilder.Timeout = DefaultConnectTimeoutSeconds;
            configureDataSource?.Invoke(builder);
            return builder.Build();
        });
        services.TryAddScoped<CorrelationContext>();
        services.TryAddScoped<ICorrelationContext>(sp => sp.GetRequiredService<CorrelationContext>());
        services.TryAddScoped<CallerContext>();
        services.TryAddScoped<ICurrentCaller>(sp => sp.GetRequiredService<CallerContext>());
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IOutbox>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IDbSession>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddHealthChecks().AddCheck<PostgresHealthCheck>(PostgresHealthCheck.Name, tags: ["ready"], timeout: TimeSpan.FromSeconds(2));
        return services;
    }

    /// <summary>
    /// Registers the retention job with the outbox and inbox rules. Call it again with more rules for a service's
    /// own tables; the job and the default rules are added once.
    /// </summary>
    public static IServiceCollection AddRetention(this IServiceCollection services, Action<RetentionOptions> configure, params RetentionRule[] extra)
    {
        if (!services.Any(d => d.ServiceType == typeof(RetentionJob)))
        {
            services.AddOptions<RetentionOptions>().BindConfiguration(RetentionOptions.SectionName).Configure(configure)
                .ValidateDataAnnotations().ValidateOnStart();
            services.AddSingleton<RetentionJob>();
            services.AddHostedService(sp => sp.GetRequiredService<RetentionJob>());
            services.AddSingleton(sp => new RetentionRule(
                "outbox", "published_at IS NOT NULL AND published_at < @Cutoff",
                TimeSpan.FromDays(sp.GetRequiredService<IOptions<RetentionOptions>>().Value.OutboxDays)));
            services.AddSingleton(sp => new RetentionRule(
                "inbox", "processed_at < @Cutoff",
                TimeSpan.FromDays(sp.GetRequiredService<IOptions<RetentionOptions>>().Value.InboxDays)));
        }

        foreach (var rule in extra)
        {
            services.AddSingleton(rule);
        }

        return services;
    }
}
