using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Shared;

namespace ResearchAgent.Contracts.Steps;

public sealed record ExecuteSynthesizerV1(
    Guid RunId, Guid StepId, int Attempt, string Question, IReadOnlyList<FindingV1> VerifiedFindings,
    decimal BudgetCapUsd) : IIntegrationMessage;
