using AgentExecution.Application.Roles;
using AgentExecution.Application.Steps;
using ResearchAgent.Contracts;

namespace AgentExecution.Application;

/// <summary>Scoped services of the application ring, as plain type pairs so the ring needs no DI package.</summary>
public static class ApplicationModule
{
    public static IEnumerable<(Type Service, Type Implementation)> ScopedServices() =>
    [
        (typeof(StepExecutor), typeof(StepExecutor)),
        (typeof(Judge), typeof(Judge)),
        (typeof(IAgentRole<ExecutePlannerV1>), typeof(Planner)),
        (typeof(IAgentRole<ExecuteSubResearcherV1>), typeof(SubResearcher)),
        (typeof(IAgentRole<ExecuteVerifierV1>), typeof(Verifier)),
        (typeof(IAgentRole<ExecuteSynthesizerV1>), typeof(Synthesizer)),
        (typeof(IAgentRole<ExecuteReportCheckV1>), typeof(ReportChecker)),
    ];
}
