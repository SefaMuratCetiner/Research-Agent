using System.Diagnostics;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.TextGeneration;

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
