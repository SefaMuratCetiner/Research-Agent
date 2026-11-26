using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;

namespace Sources.Application.LocateQuote;

public sealed record LocateQuoteQuery(Guid SnapshotId, string? Quote) : IQuery<QuoteMatchResponse>;
