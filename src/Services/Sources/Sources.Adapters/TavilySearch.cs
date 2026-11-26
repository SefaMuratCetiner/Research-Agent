using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.SearchWeb;
using Sources.Application.Shared;

namespace Sources.Adapters;

/// <summary>Tavily search API. The key is sent as a bearer token.</summary>
public sealed class TavilySearch(HttpClient http, TavilyOptions options) : IWebSearch
{
    public async Task<Result<WebSearchResult>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new InvalidOperationException("Tavily:ApiKey is not set.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.BaseUrl), "/search"))
        {
            Content = JsonContent.Create(new TavilyRequest(query, maxResults, options.SearchDepth, false, false)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return SourcesErrors.SearchUnavailable.WithMessage($"Tavily answered {(int)response.StatusCode}: {(body.Length > 200 ? body[..200] : body)}");
            }

            var payload = await response.Content.ReadFromJsonAsync<TavilyResponse>(cancellationToken);
            var results = (payload?.Results ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Url))
                .Select(r => new SearchResultItem(r.Url!, r.Title ?? r.Url!, r.Content ?? string.Empty, r.Score))
                .ToList();
            return new WebSearchResult(results, options.SearchDepth == "advanced" ? 2 : 1);
        }
        catch (HttpRequestException ex)
        {
            return SourcesErrors.SearchUnavailable.WithMessage(ex.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SourcesErrors.SearchUnavailable.WithMessage("Tavily timed out.");
        }
    }

    internal sealed record TavilyRequest(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("max_results")] int MaxResults,
        [property: JsonPropertyName("search_depth")] string SearchDepth,
        [property: JsonPropertyName("include_answer")] bool IncludeAnswer,
        [property: JsonPropertyName("include_raw_content")] bool IncludeRawContent);

    internal sealed record TavilyResponse([property: JsonPropertyName("results")] IReadOnlyList<TavilyResult>? Results);

    internal sealed record TavilyResult(
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("content")] string? Content,
        [property: JsonPropertyName("score")] double Score);
}
