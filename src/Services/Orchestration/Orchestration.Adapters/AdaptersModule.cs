using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orchestration.Application.Abstractions;

namespace Orchestration.Adapters;

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;

    /// <summary>Binds the application ports to Postgres. Persistence (data source, unit of work) is registered by the host.</summary>
    public static IServiceCollection AddOrchestrationAdapters(this IServiceCollection services)
    {
        services.AddScoped<IResearchRunRepository, ResearchRunRepository>();
        services.AddScoped<IRunEventLog, RunEventLog>();
        services.AddSingleton<IRunQueries, RunQueries>();
        services.AddSingleton<RunEventSignal>();
        services.AddSingleton<IRunEventSignal>(sp => sp.GetRequiredService<RunEventSignal>());
        services.AddHostedService(sp => sp.GetRequiredService<RunEventSignal>());
        return services;
    }
}
