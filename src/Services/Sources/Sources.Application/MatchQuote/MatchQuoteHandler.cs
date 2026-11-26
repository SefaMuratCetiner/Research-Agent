using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.Shared;

namespace Sources.Application.MatchQuote;

/// <summary>Whether the stored text at the offsets is the quote. Deterministic; no model involved.</summary>
public sealed class MatchQuoteHandler(ISnapshotStore snapshots) : IQueryHandler<MatchQuoteQuery, QuoteMatchResponse>
{
    public async Task<Result<QuoteMatchResponse>> Handle(MatchQuoteQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Quote))
        {
            return SourcesErrors.QuoteRequired;
        }

        if (await snapshots.GetAsync(request.SnapshotId, cancellationToken) is not { } snapshot)
        {
            return SourcesErrors.SnapshotNotFound;
        }

        var matched = QuoteMatcher.Matches(snapshot.Text, request.Quote, request.StartOffset, request.EndOffset);
        return new QuoteMatchResponse(matched, request.StartOffset, request.EndOffset);
    }
}
