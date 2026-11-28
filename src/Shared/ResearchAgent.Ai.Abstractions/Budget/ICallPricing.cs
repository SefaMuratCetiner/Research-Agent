using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>What a text generation call may cost, from the configured routes and price table.</summary>
public interface ICallPricing
{
    /// <summary>The routed model and the call's worst case: estimated input plus the full output allowance.</summary>
    Result<CallQuote> Quote(TextGenerationRequest request);

    /// <summary>The largest output allowance whose worst case fits in <paramref name="available"/>, or 0.</summary>
    int AffordableOutputTokens(TextGenerationRequest request, Money available);
}
