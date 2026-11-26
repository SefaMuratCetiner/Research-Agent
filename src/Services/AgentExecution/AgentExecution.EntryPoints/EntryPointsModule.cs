using AgentExecution.EntryPoints.ExecuteStep;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Messaging;

namespace AgentExecution.EntryPoints;

public static class EntryPointsModule
{
    public static IServiceCollection AddAgentExecutionEntryPoints(this IServiceCollection services)
    {
        services.AddMessageHandler<ExecutePlannerV1, StepCommandConsumer<ExecutePlannerV1>>();
        services.AddMessageHandler<ExecuteSubResearcherV1, StepCommandConsumer<ExecuteSubResearcherV1>>();
        services.AddMessageHandler<ExecuteVerifierV1, StepCommandConsumer<ExecuteVerifierV1>>();
        services.AddMessageHandler<ExecuteSynthesizerV1, StepCommandConsumer<ExecuteSynthesizerV1>>();
        services.AddMessageHandler<ExecuteReportCheckV1, StepCommandConsumer<ExecuteReportCheckV1>>();
        return services;
    }
}
