using System.Net;
using System.Net.Http.Json;
using AgentExecution.Application;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Adapters;

/// <summary>HTTP client of the Sources service. Outages map to a transient error; refusals map to expected ones.</summary>
public sealed class SourcesClient(HttpClient http) : ISourceGateway
{
    public Task<Result<SearchResponse>> SearchAsync(string callKey, string query, int maxResults, Guid runId, CancellationToken cancellationToken) =>
        SendAsync<SearchResponse>(() => http.PostAsJsonAsync("/search", new SearchRequest(query, maxResults, runId), cancellationToken), cancellationToken);

    public Task<Result<SnapshotResponse>> CaptureAsync(string url, Guid runId, CancellationToken cancellationToken) =>
        SendAsync<SnapshotResponse>(() => http.PostAsJsonAsync("/snapshots", new CaptureSnapshotRequest(url, runId), cancellationToken), cancellationToken);

    public Task<Result<QuoteMatchResponse>> LocateQuoteAsync(Guid snapshotId, string quote, CancellationToken cancellationToken) =>
        SendAsync<QuoteMatchResponse>(() => http.PostAsJsonAsync($"/snapshots/{snapshotId}/locate", new QuoteLocateRequest(quote), cancellationToken), cancellationToken);

    public Task<Result<QuoteMatchResponse>> MatchQuoteAsync(Guid snapshotId, string quote, int startOffset, int endOffset, CancellationToken cancellationToken) =>
        SendAsync<QuoteMatchResponse>(() => http.PostAsJsonAsync($"/snapshots/{snapshotId}/match", new QuoteMatchRequest(quote, startOffset, endOffset), cancellationToken), cancellationToken);

    private static async Task<Result<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (HttpRequestException ex)
        {
            return AgentErrors.SourcesUnavailable.WithMessage(ex.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AgentErrors.SourcesUnavailable.WithMessage("The Sources service timed out.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var value = await response.Content.ReadFromJsonAsync<T>(cancellationToken);
                return value is null ? AgentErrors.SourcesUnavailable.WithMessage("Empty response.") : value;
            }

            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.StatusCode switch
            {
                HttpStatusCode.NotFound => AgentErrors.SnapshotNotFound,
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.Forbidden or HttpStatusCode.Conflict
                    => AgentErrors.CaptureFailed.WithMessage(Trim(detail)),
                _ => AgentErrors.SourcesUnavailable.WithMessage($"{(int)response.StatusCode}: {Trim(detail)}"),
            };
        }
    }

    private static string Trim(string text) => text.Length > 300 ? text[..300] : text;
}

/// <summary>HTTP client of the Knowledge service.</summary>
public sealed class KnowledgeClient(HttpClient http) : IKnowledgeGateway
{
    public async Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("/knowledge/search", new KnowledgeSearchRequest(query, top), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return AgentErrors.KnowledgeUnavailable.WithMessage($"Knowledge answered {(int)response.StatusCode}.");
            }

            var body = await response.Content.ReadFromJsonAsync<KnowledgeSearchResponse>(cancellationToken);
            return Result.Success<IReadOnlyList<KnowledgeHit>>(body?.Hits ?? []);
        }
        catch (HttpRequestException ex)
        {
            return AgentErrors.KnowledgeUnavailable.WithMessage(ex.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AgentErrors.KnowledgeUnavailable.WithMessage("The Knowledge service timed out.");
        }
    }
}
