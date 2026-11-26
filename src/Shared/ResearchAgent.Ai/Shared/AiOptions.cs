using ResearchAgent.Ai.Embeddings;
using ResearchAgent.Ai.Prices;
using ResearchAgent.Ai.Providers;
using ResearchAgent.Ai.TextGeneration;

namespace ResearchAgent.Ai.Shared;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public ProviderOptions Anthropic { get; set; } = new();
    public ProviderOptions OpenAI { get; set; } = new();

    /// <summary>Purpose (plan, extract, judge, synthesize) to provider and model.</summary>
    public Dictionary<string, RouteOptions> Routes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Model id to price. Every routed model and the embedding model must have one.</summary>
    public Dictionary<string, ModelPrice> Prices { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public EmbeddingOptions Embedding { get; set; } = new();

    /// <summary>Characters per token used to estimate input tokens before a call. Lower is more conservative.</summary>
    public double CharactersPerToken { get; set; } = 3.0;

    /// <summary>Purposes that must run on a different provider from each other, such as extract and judge.</summary>
    public List<string[]> CrossProviderPairs { get; set; } = [];
}
