using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Usage;

/// <summary>One priced call, collected per step and reported as usage.</summary>
public sealed record UsageRecord(
    string Purpose,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    int Searches,
    Money Cost,
    bool CacheHit);
