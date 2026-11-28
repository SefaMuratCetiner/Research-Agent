using Microsoft.Extensions.Options;
using OpenAI.Embeddings;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.Ai.Common;
using ResearchAgent.Ai.Prices;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Embeddings;

/// <summary>Embeddings through OpenAI. Anthropic has no embeddings API, so this is the first adapter of the port.</summary>
public sealed class OpenAIEmbedder(IOptions<AiOptions> options, PriceCalculator prices) : ITextEmbedder
{
    public int Dimensions => options.Value.Embedding.Dimensions;

    public async Task<Result<EmbeddingResult>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
        {
            return new EmbeddingResult([], options.Value.Embedding.Model, 0, Money.Zero);
        }

        var apiKey = options.Value.OpenAI.ApiKey ?? throw new InvalidOperationException("Ai:OpenAI:ApiKey is not set.");
        var model = options.Value.Embedding.Model;
        var client = new EmbeddingClient(model, apiKey);
        OpenAIEmbeddingCollection collection = await client.GenerateEmbeddingsAsync(
            texts, new EmbeddingGenerationOptions { Dimensions = Dimensions }, cancellationToken);

        var vectors = collection.OrderBy(e => e.Index).Select(e => e.ToFloats().ToArray()).ToList();
        var tokens = collection.Usage.InputTokenCount;
        return new EmbeddingResult(vectors, model, tokens, prices.Cost(model, tokens, 0));
    }
}
