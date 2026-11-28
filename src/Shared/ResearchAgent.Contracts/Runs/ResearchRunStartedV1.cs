using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Runs;

/// <summary>Event: a research run was accepted and started.</summary>
public sealed record ResearchRunStartedV1(Guid RunId, string Question, decimal BudgetUsd, DateTimeOffset StartedAt)
    : IIntegrationMessage;
