using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Ai.Prices;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.TextGeneration;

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
