using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.TextGeneration;

public sealed record TextGenerationResult(
    string Text,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    Money Cost,
    bool CacheHit);
