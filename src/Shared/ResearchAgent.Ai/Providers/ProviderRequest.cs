using ResearchAgent.Ai.Abstractions.TextGeneration;

namespace ResearchAgent.Ai.Providers;

/// <summary>A request after routing: provider and model are chosen.</summary>
public sealed record ProviderRequest(string Model, string? Effort, TextGenerationRequest Request);
