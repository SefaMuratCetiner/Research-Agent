using System.Diagnostics;
using AgentExecution.Application.Common;
using AgentExecution.Application.ExecuteStep;
using AgentExecution.Application.Roles;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.Contracts.Steps;

namespace AgentExecution.Application;

/// <summary>Registration entry point of the application ring, as plain values so the ring needs no DI package.</summary>
public static class ApplicationModule
{
    public static UseCaseOptions UseCases { get; } = new(new ActivitySource("AgentExecution"), AgentErrors.InvalidRequest);

    /// <summary>Scoped services that are not use cases: the executor, the judge and each role, by command and untyped.</summary>
    public static IEnumerable<(Type Service, Type Implementation)> ScopedServices() =>
    [
        (typeof(StepExecutor), typeof(StepExecutor)),
        (typeof(Judge), typeof(Judge)),
        (typeof(IAgentRole<ExecutePlannerV1>), typeof(Planner)),
        (typeof(IAgentRole<ExecuteSubResearcherV1>), typeof(SubResearcher)),
        (typeof(IAgentRole<ExecuteVerifierV1>), typeof(Verifier)),
        (typeof(IAgentRole<ExecuteSynthesizerV1>), typeof(Synthesizer)),
        (typeof(IAgentRole<ExecuteReportCheckV1>), typeof(ReportChecker)),
        (typeof(IAgentRole), typeof(Planner)),
        (typeof(IAgentRole), typeof(SubResearcher)),
        (typeof(IAgentRole), typeof(Verifier)),
        (typeof(IAgentRole), typeof(Synthesizer)),
        (typeof(IAgentRole), typeof(ReportChecker)),
    ];
}
