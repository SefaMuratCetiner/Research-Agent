using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.ModelCalls;

/// <summary>A stored model response, keyed by the deterministic call key.</summary>
public sealed record StoredModelCall(
    string CallKey,
    string Purpose,
    string Provider,
    string Model,
    string ResponseText,
    long InputTokens,
    long OutputTokens,
    Money Cost,
    long LatencyMilliseconds,
    DateTimeOffset CreatedAt);
