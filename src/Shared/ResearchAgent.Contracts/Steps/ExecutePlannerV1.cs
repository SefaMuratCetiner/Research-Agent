using ResearchAgent.Contracts.Shared;

namespace ResearchAgent.Contracts.Steps;

/// <summary>Command from Orchestration to Agent Execution: plan the run.</summary>
public sealed record ExecutePlannerV1(
    Guid RunId, Guid StepId, int Attempt, string Question, decimal BudgetCapUsd) : IIntegrationMessage;
