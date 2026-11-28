using ResearchAgent.Contracts.Common;
using ResearchAgent.Contracts.Runs;

namespace ResearchAgent.Contracts.Steps;

public sealed record ExecuteVerifierV1(
    Guid RunId, Guid StepId, int Attempt, IReadOnlyList<FindingV1> Findings, decimal BudgetCapUsd) : IIntegrationMessage;
