using ResearchAgent.Contracts.Common;
using ResearchAgent.Contracts.Runs;

namespace ResearchAgent.Contracts.Steps;

public sealed record ExecuteReportCheckV1(
    Guid RunId, Guid StepId, int Attempt, ReportV1 Report, IReadOnlyList<FindingV1> Findings,
    decimal BudgetCapUsd) : IIntegrationMessage;
