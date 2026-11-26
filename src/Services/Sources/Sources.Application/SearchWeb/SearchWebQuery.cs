using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.SearchWeb;

public sealed record SearchWebQuery(string? Query, int MaxResults) : IQuery<SearchResponse>;
