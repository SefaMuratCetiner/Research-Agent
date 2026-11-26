using ResearchAgent.Contracts.Shared;

namespace ResearchAgent.Contracts.Steps;

public sealed record ExecuteSubResearcherV1(
    Guid RunId, Guid StepId, int Attempt, string Question, string SubQuestion,
    IReadOnlyList<string> Queries, decimal BudgetCapUsd) : IIntegrationMessage;
