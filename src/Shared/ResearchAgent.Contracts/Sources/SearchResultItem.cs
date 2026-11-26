namespace ResearchAgent.Contracts.Sources;

public sealed record SearchResultItem(string Url, string Title, string Snippet, double Score);
