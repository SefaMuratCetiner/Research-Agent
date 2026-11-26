using ResearchAgent.Contracts.Shared;

namespace ResearchAgent.Contracts.Usage;

public sealed record TokenUsageRecordedV1(
    Guid? RunId,
    Guid? StepId,
    string Service,
    string Purpose,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    int Searches,
    decimal CostUsd,
    bool CacheHit,
    DateTimeOffset OccurredAt) : IIntegrationMessage;
