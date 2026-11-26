namespace ResearchAgent.Ai.Providers;

public sealed record ProviderResponse(string Text, long InputTokens, long OutputTokens);
