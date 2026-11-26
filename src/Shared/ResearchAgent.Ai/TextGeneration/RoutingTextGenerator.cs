using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Prices;
using ResearchAgent.Ai.Providers;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.TextGeneration;

/// <summary>Innermost generator: sends the request to the routed provider and prices the actual usage.</summary>
public sealed class RoutingTextGenerator(
    IEnumerable<IModelProvider> providers,
    RouteResolver routes,
    PriceCalculator prices) : ITextGenerator
{
    private readonly Dictionary<string, IModelProvider> _providers =
        providers.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

    public async Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        var route = routes.Resolve(request);
        if (route.IsFailure)
        {
            return route.Error;
        }

        if (!_providers.TryGetValue(route.Value.Provider, out var provider))
        {
            throw new InvalidOperationException($"Provider '{route.Value.Provider}' is not registered.");
        }

        var response = await provider.CompleteAsync(new ProviderRequest(route.Value.Model, route.Value.Effort, request), cancellationToken);
        if (response.IsFailure)
        {
            return response.Error;
        }

        var value = response.Value;
        return new TextGenerationResult(
            value.Text, provider.Name, route.Value.Model, value.InputTokens, value.OutputTokens,
            prices.Cost(route.Value.Model, value.InputTokens, value.OutputTokens), CacheHit: false);
    }
}
