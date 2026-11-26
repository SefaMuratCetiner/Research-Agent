namespace Provenance.Application.Shared;

public sealed record CostLine(string Purpose, string Provider, string Model, long Calls, long CacheHits, long InputTokens, long OutputTokens,
    long Searches, decimal CostUsd);
