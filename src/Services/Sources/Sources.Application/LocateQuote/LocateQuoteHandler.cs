using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.Common;

namespace Sources.Application.LocateQuote;

/// <summary>Where the quote occurs in the snapshot, after normalisation, as offsets into the stored text.</summary>
public sealed class LocateQuoteHandler(ISnapshotStore snapshots) : IQueryHandler<LocateQuoteQuery, QuoteMatchResponse>
{
    public async Task<Result<QuoteMatchResponse>> Handle(LocateQuoteQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Quote))
        {
            return SourcesErrors.QuoteRequired;
        }

        if (await snapshots.GetAsync(request.SnapshotId, cancellationToken) is not { } snapshot)
        {
            return SourcesErrors.SnapshotNotFound;
        }

        var match = QuoteMatcher.Locate(snapshot.Text, request.Quote);
        return match is null ? new QuoteMatchResponse(false, -1, -1) : new QuoteMatchResponse(true, match.StartOffset, match.EndOffset);
    }
}
