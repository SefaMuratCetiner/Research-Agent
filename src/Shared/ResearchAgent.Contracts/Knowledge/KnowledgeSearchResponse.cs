namespace ResearchAgent.Contracts.Knowledge;

public sealed record KnowledgeSearchResponse(IReadOnlyList<KnowledgeHit> Hits);
