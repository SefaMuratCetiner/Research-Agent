using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;
using Sources.Application.Text;

namespace Sources.Application.Features;

public sealed class SnapshotQueriesHandler(ISnapshotStore snapshots)
{
    public async Task<Result<SnapshotResponse>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await snapshots.GetAsync(id, cancellationToken) is { } s ? CaptureSnapshotHandler.ToResponse(s) : SourcesErrors.SnapshotNotFound;

    /// <summary>Where the quote occurs in the snapshot, after normalisation, as offsets into the stored text.</summary>
    public async Task<Result<QuoteMatchResponse>> LocateAsync(Guid id, QuoteLocateRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Quote))
        {
            return SourcesErrors.QuoteRequired;
        }

        if (await snapshots.GetAsync(id, cancellationToken) is not { } snapshot)
        {
            return SourcesErrors.SnapshotNotFound;
        }

        var match = QuoteMatcher.Locate(snapshot.Text, request.Quote);
        return match is null ? new QuoteMatchResponse(false, -1, -1) : new QuoteMatchResponse(true, match.StartOffset, match.EndOffset);
    }

    /// <summary>Whether the stored text at the offsets is the quote. Deterministic; no model involved.</summary>
    public async Task<Result<QuoteMatchResponse>> MatchAsync(Guid id, QuoteMatchRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Quote))
        {
            return SourcesErrors.QuoteRequired;
        }

        if (await snapshots.GetAsync(id, cancellationToken) is not { } snapshot)
        {
            return SourcesErrors.SnapshotNotFound;
        }

        var matched = QuoteMatcher.Matches(snapshot.Text, request.Quote, request.StartOffset, request.EndOffset);
        return new QuoteMatchResponse(matched, request.StartOffset, request.EndOffset);
    }
}
