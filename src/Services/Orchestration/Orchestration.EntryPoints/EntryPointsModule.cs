using Microsoft.Extensions.DependencyInjection;
using Orchestration.EntryPoints.Jobs;
using Orchestration.EntryPoints.Messaging;
using ResearchAgent.Contracts;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints;

public static class EntryPointsModule
{
    public static IServiceCollection AddOrchestrationEntryPoints(this IServiceCollection services, LeaseRecoveryOptions leaseRecovery)
    {
        services.AddEndpoints(typeof(EntryPointsModule).Assembly);
        services.AddMessageHandler<AgentStepCompletedV1, AgentStepCompletedHandler>();
        services.AddMessageHandler<AgentStepFailedV1, AgentStepFailedHandler>();
        services.AddSingleton(leaseRecovery);
        services.AddSingleton<LeaseRecoveryJob>();
        services.AddHostedService(sp => sp.GetRequiredService<LeaseRecoveryJob>());
        return services;
    }
}
