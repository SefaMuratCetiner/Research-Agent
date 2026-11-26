using Provenance.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Provenance.Application.GetRunTimeline;

public sealed record GetRunTimelineQuery(Guid RunId) : IQuery<IReadOnlyList<LedgerEntry>>;
