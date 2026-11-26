using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace Sources.Application;

public sealed record WebSearchResult(IReadOnlyList<SearchResultItem> Results, int SearchesBilled);

/// <summary>A web search provider (Tavily).</summary>
public interface IWebSearch
{
    Task<Result<WebSearchResult>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken);
}

public sealed record FetchedPage(Uri FinalUrl, int StatusCode, string ContentType, byte[] Body, string? Charset);

/// <summary>Fetches a public page. Enforces the address policy on every hop, the redirect limit and the size and time caps.</summary>
public interface IPageFetcher
{
    Task<Result<FetchedPage>> FetchAsync(Uri url, CancellationToken cancellationToken);
}

/// <summary>robots.txt of the page's host.</summary>
public interface IRobotsPolicy
{
    Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken);
}

public sealed record ExtractedContent(string Title, string Text);

/// <summary>Turns a fetched page into readable text without navigation, scripts or styling.</summary>
public interface IContentExtractor
{
    Result<ExtractedContent> Extract(FetchedPage page);
}

/// <summary>An immutable capture of a page's text at a moment. Citations point into <see cref="Text"/> by offset.</summary>
public sealed record Snapshot(
    Guid Id, Guid? RunId, string Url, string FinalUrl, string Title, string Text, string ContentHash, string ContentType,
    int StatusCode, DateTimeOffset RetrievedAt);

public interface ISnapshotStore
{
    Task<Snapshot?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Snapshot?> FindAsync(Guid runId, string url, CancellationToken cancellationToken);

    /// <summary>
    /// Adds inside the current unit of work. If the run already has a snapshot of the URL (a concurrent capture won),
    /// returns that one instead.
    /// </summary>
    Task<Snapshot> AddAsync(Snapshot snapshot, CancellationToken cancellationToken);
}
