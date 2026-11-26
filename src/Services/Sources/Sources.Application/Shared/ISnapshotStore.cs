namespace Sources.Application.Shared;

public interface ISnapshotStore
{
    Task<Snapshot?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Snapshot?> FindAsync(Guid runId, string url, CancellationToken cancellationToken);

    /// <summary>
    /// Adds inside the current unit of work. If the run already has a snapshot of the URL (a concurrent capture won),
    /// returns that one instead.
    /// </summary>
    Task<Snapshot> AddAsync(Snapshot snapshot, CancellationToken cancellationToken);
}
