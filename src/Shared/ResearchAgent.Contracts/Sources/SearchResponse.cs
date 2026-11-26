namespace ResearchAgent.Contracts.Sources;

public sealed record SearchResponse(IReadOnlyList<SearchResultItem> Results, int SearchesBilled);
