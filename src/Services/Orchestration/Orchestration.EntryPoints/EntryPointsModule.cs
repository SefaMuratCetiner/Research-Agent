using Microsoft.Extensions.DependencyInjection;
using Orchestration.EntryPoints.RecordStepCompleted;
using Orchestration.EntryPoints.RecordStepFailed;
using Orchestration.EntryPoints.RecordStepStarted;
using Orchestration.EntryPoints.RecoverExpiredLeases;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints;

public static class EntryPointsModule
{
    public static IServiceCollection AddOrchestrationEntryPoints(this IServiceCollection services, LeaseRecoveryOptions leaseRecovery)
    {
        services.AddEndpoints(typeof(EntryPointsModule).Assembly);
        services.AddMessageHandler<AgentStepCompletedV1, AgentStepCompletedConsumer>();
        services.AddMessageHandler<AgentStepFailedV1, AgentStepFailedConsumer>();
        services.AddMessageHandler<AgentStepStartedV1, AgentStepStartedConsumer>();
        services.AddSingleton(leaseRecovery);
        services.AddSingleton<LeaseRecoveryJob>();
        services.AddHostedService(sp => sp.GetRequiredService<LeaseRecoveryJob>());
        return services;
    }
}
