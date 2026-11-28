using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Common;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Prices;

/// <summary>Prices calls from the configured price table.</summary>
public sealed class PriceCalculator(IOptions<AiOptions> options)
{
    public Money Cost(string model, long inputTokens, long outputTokens)
    {
        var price = Price(model);
        return Money.FromUsd(inputTokens * price.InputPerMillionUsd / 1_000_000m + outputTokens * price.OutputPerMillionUsd / 1_000_000m);
    }

    /// <summary>Worst case for a call: estimated input tokens plus the full output allowance.</summary>
    public Money Estimate(string model, TextGenerationRequest request)
    {
        var characters = request.SystemPrompt.Length + request.Messages.Sum(m => m.Content.Length) + (request.JsonSchema?.Length ?? 0);
        var inputTokens = (long)Math.Ceiling(characters / options.Value.CharactersPerToken) + 64;
        return Cost(model, inputTokens, request.MaxOutputTokens);
    }

    /// <summary>The largest output allowance whose worst case fits in <paramref name="available"/>, or 0.</summary>
    public int AffordableOutputTokens(string model, TextGenerationRequest request, Money available)
    {
        var price = Price(model);
        if (price.OutputPerMillionUsd <= 0)
        {
            return request.MaxOutputTokens;
        }

        var inputOnly = Estimate(model, request with { MaxOutputTokens = 0 });
        var left = available - inputOnly;
        if (left <= Money.Zero)
        {
            return 0;
        }

        var tokens = left.Usd * 1_000_000m / price.OutputPerMillionUsd;
        return (int)Math.Min(request.MaxOutputTokens, Math.Floor(tokens));
    }

    public Money EstimateEmbedding(string model, IReadOnlyList<string> texts) =>
        Cost(model, (long)Math.Ceiling(texts.Sum(t => t.Length) / options.Value.CharactersPerToken) + texts.Count, 0);

    private ModelPrice Price(string model) =>
        options.Value.Prices.TryGetValue(model, out var price)
            ? price
            : throw new InvalidOperationException($"No price configured for model '{model}'.");
}
