using ResearchAgent.Ai.Providers;

namespace ResearchAgent.Ai.Embeddings;

public sealed class EmbeddingOptions
{
    public string Provider { get; set; } = ProviderNames.OpenAI;
    public string Model { get; set; } = "text-embedding-3-small";
    public int Dimensions { get; set; } = 1536;
}
