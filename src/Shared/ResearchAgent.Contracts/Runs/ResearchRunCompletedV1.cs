using ResearchAgent.Contracts.Shared;

namespace ResearchAgent.Contracts.Runs;

public sealed record ResearchRunCompletedV1(
    Guid RunId,
    string Question,
    string Status,
    ReportV1? Report,
    IReadOnlyList<FindingV1> VerifiedFindings,
    decimal SpentUsd,
    DateTimeOffset CompletedAt,
    string? FailureCode) : IIntegrationMessage;
