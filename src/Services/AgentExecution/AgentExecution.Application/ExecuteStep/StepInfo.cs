using ResearchAgent.Contracts.Shared;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>Who and what a step command is about, read the same way for every role.</summary>
public sealed record StepInfo(Guid RunId, Guid StepId, int Attempt, string Role, Money Cap)
{
    public static StepInfo Of(IIntegrationMessage command) => command switch
    {
        ExecutePlannerV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Planner, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteSubResearcherV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.SubResearcher, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteVerifierV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Verifier, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteSynthesizerV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Synthesizer, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteReportCheckV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.ReportChecker, Money.FromUsd(c.BudgetCapUsd)),
        _ => throw new ArgumentException($"{command.GetType().Name} is not a step command.", nameof(command)),
    };
}
