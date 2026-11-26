using AgentExecution.EntryPoints.ExecuteStep;
using AgentExecution.EntryPoints.RecordRunFinished;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Messaging;
using ResearchAgent.Web;

namespace AgentExecution.EntryPoints;

public static class EntryPointsModule
{
    public static IServiceCollection AddAgentExecutionEntryPoints(this IServiceCollection services)
    {
        services.AddEndpoints(typeof(EntryPointsModule).Assembly);
        services.AddMessageHandler<ExecutePlannerV1, StepCommandConsumer<ExecutePlannerV1>>();
        services.AddMessageHandler<ExecuteSubResearcherV1, StepCommandConsumer<ExecuteSubResearcherV1>>();
        services.AddMessageHandler<ExecuteVerifierV1, StepCommandConsumer<ExecuteVerifierV1>>();
        services.AddMessageHandler<ExecuteSynthesizerV1, StepCommandConsumer<ExecuteSynthesizerV1>>();
        services.AddMessageHandler<ExecuteReportCheckV1, StepCommandConsumer<ExecuteReportCheckV1>>();
        services.AddMessageHandler<ResearchRunCompletedV1, RunCompletedConsumer>();
        return services;
    }
}
