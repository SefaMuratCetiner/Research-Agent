using System.Collections.Concurrent;
using System.Text.Json;
using AgentExecution.Application;
using ResearchAgent.Ai;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests;

/// <summary>Answers each purpose with a scripted function, as a given provider.</summary>
internal sealed class ScriptedModels : ITextGenerator
{
    public ConcurrentBag<TextGenerationRequest> Requests { get; } = [];
    public Dictionary<string, Func<TextGenerationRequest, object>> Answers { get; } = [];
    public Func<TextGenerationRequest, string> ProviderFor { get; set; } = r => r.Purpose == Purposes.Judge
        ? (r.AvoidProvider == "openai" ? "anthropic" : "openai")
        : "anthropic";

    public Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (!Answers.TryGetValue(request.Purpose, out var answer))
        {
            return Task.FromResult(Result.Failure<TextGenerationResult>(AiErrors.UnknownPurpose));
        }

        var value = answer(request);
        if (value is Error error)
        {
            return Task.FromResult(Result.Failure<TextGenerationResult>(error));
        }

        var text = value as string ?? JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Task.FromResult(Result.Success(new TextGenerationResult(text, ProviderFor(request), "model", 10, 10, Money.FromUsd(0.001m), false)));
    }
}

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

internal sealed class FakeKnowledge(params FindingV1[] findings) : IKnowledgeGateway
{
    public Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<KnowledgeHit>>(findings.Select(f => new KnowledgeHit(f, Guid.NewGuid(), 1)).ToList()));
}

internal sealed class RecordingOutbox : IOutbox
{
    public List<IIntegrationMessage> Messages { get; } = [];
    public void Enqueue(IIntegrationMessage message, Guid? correlationId = null) => Messages.Add(message);
}

internal sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; } = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
}

internal static class Data
{
    public static FindingV1 Finding(string claim = "Claim.", string quote = "A quote long enough.", string provider = "anthropic", Guid? snapshot = null) =>
        new(Guid.NewGuid(), claim, quote, snapshot ?? Guid.NewGuid(), 0, quote.Length, "https://example.org", "Example", DateTimeOffset.UnixEpoch, "sha256:x", provider);
}
