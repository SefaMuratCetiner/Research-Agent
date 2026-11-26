using System.Diagnostics;
using Microsoft.Extensions.Options;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai;

/// <summary>Resolves the route for a purpose.</summary>
public sealed class RouteResolver(IOptions<AiOptions> options)
{
    public Result<RouteOptions> Resolve(TextGenerationRequest request)
    {
        var routes = options.Value.Routes;
        if (!routes.TryGetValue(request.Purpose, out var route))
        {
            return AiErrors.UnknownPurpose.WithMessage($"No route is configured for purpose '{request.Purpose}'.");
        }

        if (request.AvoidProvider is { } avoid
            && string.Equals(route.Provider, avoid, StringComparison.OrdinalIgnoreCase)
            && routes.TryGetValue(request.Purpose + "-alt", out var alternate))
        {
            return alternate;
        }

        return route;
    }
}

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

/// <summary>
/// Reserves the worst-case cost against the step's cap before the call and commits the actual cost after it, so a
/// step can never spend past its cap, even with parallel calls.
/// </summary>
public sealed class BudgetingTextGenerator(
    ITextGenerator inner,
    IBudgetMeter meter,
    RouteResolver routes,
    PriceCalculator prices,
    IUsageRecorder usage) : ITextGenerator
{
    internal const int MinimumOutputTokens = 256;

    public async Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        var route = routes.Resolve(request);
        if (route.IsFailure)
        {
            return route.Error;
        }

        var estimate = prices.Estimate(route.Value.Model, request);
        var reservation = meter.TryReserve(estimate);
        if (reservation.IsFailure)
        {
            // Shrink the output allowance to what the step can still afford, unless that leaves too little to be useful.
            var affordable = prices.AffordableOutputTokens(route.Value.Model, request, meter.Remaining);
            if (affordable < Math.Max(MinimumOutputTokens, request.MaxOutputTokens / 4))
            {
                return reservation.Error;
            }

            request = request with { MaxOutputTokens = affordable };
            estimate = prices.Estimate(route.Value.Model, request);
            reservation = meter.TryReserve(estimate);
            if (reservation.IsFailure)
            {
                return reservation.Error;
            }
        }

        Result<TextGenerationResult> result;
        try
        {
            result = await inner.GenerateAsync(request, cancellationToken);
        }
        catch
        {
            // The provider may have billed a failed call; charging the estimate keeps the cap safe.
            meter.Commit(estimate, estimate);
            throw;
        }

        if (result.IsFailure)
        {
            // A refused or truncated response was still billed. Charge the worst case so the cap stays honest.
            meter.Commit(estimate, estimate);
            usage.Record(new UsageRecord(request.Purpose, route.Value.Provider, route.Value.Model, 0, 0, 0, estimate, CacheHit: false));
            return result;
        }

        var value = result.Value;
        meter.Commit(estimate, value.Cost);
        usage.Record(new UsageRecord(request.Purpose, value.Provider, value.Model, value.InputTokens, value.OutputTokens, 0, value.Cost, CacheHit: false));
        return result;
    }
}

/// <summary>
/// Outermost generator: returns a stored response for a call key seen before (a resumed step pays nothing), and
/// stores each new response before the caller continues.
/// </summary>
public sealed class CachingTextGenerator(
    ITextGenerator inner,
    IModelCallStore store,
    IUsageRecorder usage,
    IClock clock) : ITextGenerator
{
    public async Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        var stored = await store.FindAsync(request.CallKey, cancellationToken);
        if (stored is not null)
        {
            usage.Record(new UsageRecord(request.Purpose, stored.Provider, stored.Model, 0, 0, 0, Money.Zero, CacheHit: true));
            return new TextGenerationResult(stored.ResponseText, stored.Provider, stored.Model, stored.InputTokens,
                stored.OutputTokens, Money.Zero, CacheHit: true);
        }

        var stopwatch = Stopwatch.StartNew();
        var result = await inner.GenerateAsync(request, cancellationToken);
        if (result.IsSuccess)
        {
            var value = result.Value;
            await store.SaveAsync(new StoredModelCall(request.CallKey, request.Purpose, value.Provider, value.Model, value.Text,
                value.InputTokens, value.OutputTokens, value.Cost, stopwatch.ElapsedMilliseconds, clock.UtcNow), cancellationToken);
        }

        return result;
    }
}
