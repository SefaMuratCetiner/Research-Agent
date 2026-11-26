using Provenance.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Provenance.Application.GetCosts;

/// <summary>Spend between two instants; the last 30 days when neither is given.</summary>
public sealed record GetCostsQuery(DateTimeOffset? From, DateTimeOffset? To) : IQuery<IReadOnlyList<CostLine>>;
