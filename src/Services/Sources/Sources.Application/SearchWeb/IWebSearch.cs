using ResearchAgent.SharedKernel;

namespace Sources.Application.SearchWeb;

/// <summary>A web search provider (Tavily).</summary>
public interface IWebSearch
{
    Task<Result<WebSearchResult>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken);
}
