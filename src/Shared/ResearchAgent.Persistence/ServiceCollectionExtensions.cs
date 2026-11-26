using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Persistence;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the data source, the scoped unit of work and the ports it implements.</summary>
    public static IServiceCollection AddPostgresPersistence(
        this IServiceCollection services, string connectionString, Action<NpgsqlDataSourceBuilder>? configureDataSource = null)
    {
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
            configureDataSource?.Invoke(builder);
            return builder.Build();
        });
        services.TryAddScoped<CorrelationContext>();
        services.TryAddScoped<ICorrelationContext>(sp => sp.GetRequiredService<CorrelationContext>());
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IOutbox>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IDbSession>(sp => sp.GetRequiredService<UnitOfWork>());
        services.AddScoped<IInboxRecorder>(sp => sp.GetRequiredService<UnitOfWork>());
        return services;
    }
}
