using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Knowledge;

namespace Knowledge.Application.SearchKnowledge;

public sealed record SearchKnowledgeQuery(string? Query, int Top) : IQuery<KnowledgeSearchResponse>;
