using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.Common;

namespace Sources.Application.CaptureSnapshot;

/// <summary>
/// Captures a page as an immutable snapshot. Within a run the same URL returns the snapshot taken first, so a resumed
/// step cites the same text. The snapshot and its <see cref="SourcesCapturedV1"/> event commit together.
/// </summary>
public sealed class CaptureSnapshotHandler(
    ISnapshotStore snapshots,
    IRobotsPolicy robots,
    IPageFetcher fetcher,
    IContentExtractor extractor,
    IOutbox outbox,
    IUnitOfWork unitOfWork,
    IIdGenerator ids,
    IClock clock) : ICommandHandler<CaptureSnapshotCommand, SnapshotResponse>
{
    public async Task<Result<SnapshotResponse>> Handle(CaptureSnapshotCommand request, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(request.Url?.Trim(), UriKind.Absolute, out var url) || !AddressPolicy.IsAllowedScheme(url))
        {
            return SourcesErrors.InvalidUrl;
        }

        if (!AddressPolicy.IsAllowedUri(url))
        {
            return SourcesErrors.BlockedAddress;
        }

        var key = SnapshotText.Canonical(url);
        if (request.RunId is { } runId && await snapshots.FindAsync(runId, key, cancellationToken) is { } existing)
        {
            return SnapshotText.ToResponse(existing);
        }

        if (!await robots.IsAllowedAsync(url, cancellationToken))
        {
            return SourcesErrors.BlockedByRobots;
        }

        var page = await fetcher.FetchAsync(url, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var content = extractor.Extract(page.Value);
        if (content.IsFailure)
        {
            return content.Error;
        }

        var snapshot = new Snapshot(
            ids.NewId(), request.RunId, key, page.Value.FinalUrl.ToString(), content.Value.Title, content.Value.Text,
            SnapshotText.Hash(content.Value.Text), page.Value.ContentType, page.Value.StatusCode, clock.UtcNow);
        var stored = await snapshots.AddAsync(snapshot, cancellationToken);
        if (stored.Id != snapshot.Id)
        {
            // Another capture of the same page in this run won the race: keep its snapshot and write nothing.
            await unitOfWork.RollbackAsync(cancellationToken);
            return SnapshotText.ToResponse(stored);
        }

        // The transaction behaviour commits the snapshot and this event together.
        outbox.Enqueue(new SourcesCapturedV1(snapshot.Id, snapshot.Url, snapshot.Title, snapshot.ContentHash, snapshot.RetrievedAt, snapshot.RunId),
            snapshot.RunId);
        return SnapshotText.ToResponse(snapshot);
    }
}
