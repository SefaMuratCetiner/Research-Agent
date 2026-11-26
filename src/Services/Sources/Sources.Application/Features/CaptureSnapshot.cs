using System.Security.Cryptography;
using System.Text;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;
using Sources.Application.Text;

namespace Sources.Application.Features;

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
    IClock clock)
{
    public async Task<Result<SnapshotResponse>> Handle(CaptureSnapshotRequest request, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(request.Url?.Trim(), UriKind.Absolute, out var url) || !AddressPolicy.IsAllowedScheme(url))
        {
            return SourcesErrors.InvalidUrl;
        }

        if (!AddressPolicy.IsAllowedUri(url))
        {
            return SourcesErrors.BlockedAddress;
        }

        var key = Canonical(url);
        if (request.RunId is { } runId && await snapshots.FindAsync(runId, key, cancellationToken) is { } existing)
        {
            return ToResponse(existing);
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
            Hash(content.Value.Text), page.Value.ContentType, page.Value.StatusCode, clock.UtcNow);
        var stored = await snapshots.AddAsync(snapshot, cancellationToken);
        if (stored.Id != snapshot.Id)
        {
            await unitOfWork.RollbackAsync(cancellationToken);
            return ToResponse(stored);
        }

        outbox.Enqueue(new SourcesCapturedV1(snapshot.Id, snapshot.Url, snapshot.Title, snapshot.ContentHash, snapshot.RetrievedAt, snapshot.RunId),
            snapshot.RunId);
        await unitOfWork.CommitAsync(cancellationToken);
        return ToResponse(snapshot);
    }

    /// <summary>The URL without its fragment: two links to the same page share a snapshot.</summary>
    internal static string Canonical(Uri url) => new UriBuilder(url) { Fragment = string.Empty }.Uri.AbsoluteUri;

    internal static string Hash(string text) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    internal static SnapshotResponse ToResponse(Snapshot s) => new(s.Id, s.Url, s.Title, s.Text, s.ContentHash, s.RetrievedAt);
}
