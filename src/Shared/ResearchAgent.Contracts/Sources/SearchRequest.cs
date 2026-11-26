namespace ResearchAgent.Contracts.Sources;

/// <summary>Internal HTTP contract between services. Each service maps it to its own use-case types.</summary>
public sealed record SearchRequest(string Query, int MaxResults, Guid? RunId);
