using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.MatchQuote;

public sealed record MatchQuoteQuery(Guid SnapshotId, string? Quote, int StartOffset, int EndOffset) : IQuery<QuoteMatchResponse>;
