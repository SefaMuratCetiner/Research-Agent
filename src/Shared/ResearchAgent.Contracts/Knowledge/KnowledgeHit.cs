using ResearchAgent.Contracts.Runs;

namespace ResearchAgent.Contracts.Knowledge;

public sealed record KnowledgeHit(FindingV1 Finding, Guid RunId, double Score);
