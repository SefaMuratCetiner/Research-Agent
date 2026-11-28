using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>
/// The budget rule for model calls. Reserves the worst-case cost against the step's cap before the call and commits
/// the actual cost after it, so a step can never spend past its cap, even with parallel calls. When the worst case
/// does not fit, the output allowance shrinks to what is left, unless that leaves too little to be useful. A failed
/// call is charged its worst case, because the provider may have billed it.
/// </summary>
public sealed class BudgetingTextGenerator(
    ITextGenerator inner,
    IBudgetMeter meter,
    ICallPricing pricing,
    IUsageRecorder usage) : ITextGenerator
{
    internal const int MinimumOutputTokens = 256;

    public async Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        var quote = pricing.Quote(request);
        if (quote.IsFailure)
        {
            return quote.Error;
        }

        var estimate = quote.Value.WorstCase;
        var reservation = await meter.TryReserveAsync(estimate, cancellationToken);
        if (reservation.IsFailure)
        {
            if (reservation.Error.Code != AiErrors.BudgetExceeded.Code)
            {
                return reservation.Error; // The meter stopped the step (it finished elsewhere, or the run ended).
            }

            // Shrink the output allowance to what the step can still afford, unless that leaves too little to be useful.
            var remaining = await meter.RemainingAsync(cancellationToken);
            var affordable = pricing.AffordableOutputTokens(request, remaining);
            if (affordable < Math.Max(MinimumOutputTokens, request.MaxOutputTokens / 4))
            {
                return reservation.Error;
            }

            request = request with { MaxOutputTokens = affordable };
            quote = pricing.Quote(request);
            if (quote.IsFailure)
            {
                return quote.Error;
            }

            estimate = quote.Value.WorstCase;
            reservation = await meter.TryReserveAsync(estimate, cancellationToken);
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
            await meter.CommitAsync(estimate, estimate, CancellationToken.None);
            throw;
        }

        if (result.IsFailure)
        {
            // A refused or truncated response was still billed. Charge the worst case so the cap stays honest.
            await meter.CommitAsync(estimate, estimate, CancellationToken.None);
            usage.Record(new UsageRecord(request.Purpose, quote.Value.Provider, quote.Value.Model, 0, 0, 0, estimate, CacheHit: false));
            return result;
        }

        var value = result.Value;
        await meter.CommitAsync(estimate, value.Cost, CancellationToken.None);
        usage.Record(new UsageRecord(request.Purpose, value.Provider, value.Model, value.InputTokens, value.OutputTokens, 0, value.Cost, CacheHit: false));
        return result;
    }
}
