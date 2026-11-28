using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.TextGeneration;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Prices;

/// <summary>Prices calls from the configured routes and price table.</summary>
public sealed class ConfiguredCallPricing(RouteResolver routes, PriceCalculator prices) : ICallPricing
{
    public Result<CallQuote> Quote(TextGenerationRequest request)
    {
        var route = routes.Resolve(request);
        if (route.IsFailure)
        {
            return route.Error;
        }

        return Result.Success(new CallQuote(route.Value.Provider, route.Value.Model, prices.Estimate(route.Value.Model, request)));
    }

    public int AffordableOutputTokens(TextGenerationRequest request, Money available)
    {
        var route = routes.Resolve(request);
        return route.IsFailure ? 0 : prices.AffordableOutputTokens(route.Value.Model, request, available);
    }
}
