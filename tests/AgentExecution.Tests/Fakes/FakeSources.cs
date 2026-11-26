using System.Collections.Concurrent;
using AgentExecution.Application.Shared;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Fakes;

internal sealed class FakeSources : ISourceGateway
{
    public Dictionary<string, string> Pages { get; } = [];
    public ConcurrentDictionary<Guid, SnapshotResponse> Snapshots { get; } = new();
    public List<string> Searches { get; } = [];
    public bool Down { get; set; }

    public Task<Result<SearchResponse>> SearchAsync(string callKey, string query, int maxResults, Guid runId, CancellationToken cancellationToken)
    {
        if (Down)
        {
            return Task.FromResult(Result.Failure<SearchResponse>(AgentErrors.SourcesUnavailable));
        }

        lock (Searches)
        {
            Searches.Add(query);
        }

        var results = Pages.Keys.Select((url, i) => new SearchResultItem(url, "Title " + i, "snippet", 1.0 - i * 0.1)).ToList();
        return Task.FromResult(Result.Success(new SearchResponse(results, 1)));
    }

    public Task<Result<SnapshotResponse>> CaptureAsync(string url, Guid runId, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var snapshot = new SnapshotResponse(id, url, "Page " + url, Pages[url], "sha256:" + url.GetHashCode(), DateTimeOffset.UnixEpoch);
        Snapshots[id] = snapshot;
        return Task.FromResult(Result.Success(snapshot));
    }

    public Task<Result<QuoteMatchResponse>> LocateQuoteAsync(Guid snapshotId, string quote, CancellationToken cancellationToken)
    {
        var text = Snapshots[snapshotId].Text;
        var index = text.IndexOf(quote, StringComparison.Ordinal);
        return Task.FromResult(Result.Success(index < 0 ? new QuoteMatchResponse(false, -1, -1) : new QuoteMatchResponse(true, index, index + quote.Length)));
    }

    public Task<Result<QuoteMatchResponse>> MatchQuoteAsync(Guid snapshotId, string quote, int startOffset, int endOffset, CancellationToken cancellationToken)
    {
        if (Down)
        {
            return Task.FromResult(Result.Failure<QuoteMatchResponse>(AgentErrors.SourcesUnavailable));
        }

        var ok = Snapshots.TryGetValue(snapshotId, out var s) && endOffset <= s.Text.Length && startOffset >= 0
            && s.Text[startOffset..endOffset] == quote;
        return Task.FromResult(Result.Success(new QuoteMatchResponse(ok, startOffset, endOffset)));
    }
}
