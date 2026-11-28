using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Provenance.Application.GetRunTimeline;

public sealed record GetRunTimelineQuery(Guid RunId) : IQuery<IReadOnlyList<LedgerEntry>>;
