using System.Text;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.CaptureSnapshot;
using Sources.Application.SearchWeb;
using Sources.Application.Shared;

namespace ResearchAgent.IntegrationTests.Fakes;

/// <summary>A tiny web: search returns every page; fetching returns its HTML.</summary>
public sealed class FakeWeb : IWebSearch, IPageFetcher, IRobotsPolicy
{
    public IReadOnlyDictionary<string, string> Pages { get; } = new Dictionary<string, string>
    {
        ["https://docs.example/release"] =
            "<html><head><title>Release notes</title></head><body><main><h1>Release notes</h1>" +
            "<p>Widget 10 was released on November 11, 2025.</p><p>It is a long-term support release with three years of support.</p></main></body></html>",
        ["https://blog.example/features"] =
            "<html><head><title>Features</title></head><body><article><p>Widget 10 adds native vector search to the core library.</p>" +
            "<p>The new runtime starts up to 30 percent faster than Widget 9.</p></article><footer>Footer text</footer></body></html>",
    };

    public Task<Result<WebSearchResult>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken)
    {
        var results = Pages.Keys.Order().Select((url, i) => new SearchResultItem(url, "Result " + i, "snippet", 0.9 - i * 0.1)).Take(maxResults).ToList();
        return Task.FromResult(Result.Success(new WebSearchResult(results, 1)));
    }

    public Task<Result<FetchedPage>> FetchAsync(Uri url, CancellationToken cancellationToken) =>
        Task.FromResult(Pages.TryGetValue(url.AbsoluteUri, out var html)
            ? Result.Success(new FetchedPage(url, 200, "text/html", Encoding.UTF8.GetBytes(html), "utf-8"))
            : Result.Failure<FetchedPage>(SourcesErrors.FetchFailed));

    public Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken) => Task.FromResult(true);
}
