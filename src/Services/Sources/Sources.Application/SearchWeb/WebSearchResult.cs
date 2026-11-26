using ResearchAgent.Contracts.Sources;

namespace Sources.Application.SearchWeb;

public sealed record WebSearchResult(IReadOnlyList<SearchResultItem> Results, int SearchesBilled);
