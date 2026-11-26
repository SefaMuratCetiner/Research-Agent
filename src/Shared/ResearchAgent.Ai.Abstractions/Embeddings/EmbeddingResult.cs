using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Embeddings;

public sealed record EmbeddingResult(IReadOnlyList<float[]> Vectors, string Model, long InputTokens, Money Cost);
