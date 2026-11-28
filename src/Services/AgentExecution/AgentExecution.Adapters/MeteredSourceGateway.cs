using System.Diagnostics;
using System.Text.Json;
using AgentExecution.Application.Common;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Adapters;

/// <summary>
/// Decorates the Sources client for search: replays a stored result for a call key seen before (free), otherwise
/// reserves the search price against the step's budget, searches, charges what was billed and stores the result.
/// </summary>
public sealed class MeteredSourceGateway(
    ISourceGateway inner,
    IBudgetMeter meter,
    IUsageRecorder usage,
    IModelCallStore store,
    AgentExecutionOptions options,
    IClock clock) : ISourceGateway
{
    public const string SearchPurpose = "search";
    public const string SearchProvider = "tavily";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public async Task<Result<SearchResponse>> SearchAsync(string callKey, string query, int maxResults, Guid runId, CancellationToken cancellationToken)
    {
        if (await store.FindAsync(callKey, cancellationToken) is { } stored
            && JsonSerializer.Deserialize<SearchResponse>(stored.ResponseText, _json) is { } replay)
        {
            usage.Record(new UsageRecord(SearchPurpose, SearchProvider, stored.Model, 0, 0, 0, Money.Zero, CacheHit: true));
            return replay;
        }

        var price = Money.FromUsd(options.SearchCostUsd);
        var reservation = await meter.TryReserveAsync(price, cancellationToken);
        if (reservation.IsFailure)
        {
            return reservation.Error;
        }

        var stopwatch = Stopwatch.StartNew();
        var result = await inner.SearchAsync(callKey, query, maxResults, runId, cancellationToken);
        if (result.IsFailure)
        {
            await meter.ReleaseAsync(price, CancellationToken.None);
            return result;
        }

        var billed = Math.Max(result.Value.SearchesBilled, 1);
        var cost = price * billed;
        await meter.CommitAsync(price, cost, CancellationToken.None);
        usage.Record(new UsageRecord(SearchPurpose, SearchProvider, SearchPurpose, 0, 0, billed, cost, CacheHit: false));
        await store.SaveAsync(new StoredModelCall(callKey, SearchPurpose, SearchProvider, SearchPurpose,
            JsonSerializer.Serialize(result.Value, _json), 0, 0, cost, stopwatch.ElapsedMilliseconds, clock.UtcNow), cancellationToken);
        return result;
    }

    public Task<Result<SnapshotResponse>> CaptureAsync(string url, Guid runId, CancellationToken cancellationToken) =>
        inner.CaptureAsync(url, runId, cancellationToken);

    public Task<Result<QuoteMatchResponse>> LocateQuoteAsync(Guid snapshotId, string quote, CancellationToken cancellationToken) =>
        inner.LocateQuoteAsync(snapshotId, quote, cancellationToken);

    public Task<Result<QuoteMatchResponse>> MatchQuoteAsync(Guid snapshotId, string quote, int startOffset, int endOffset, CancellationToken cancellationToken) =>
        inner.MatchQuoteAsync(snapshotId, quote, startOffset, endOffset, cancellationToken);
}
