namespace Orchestration.Application.Shared;

/// <summary>Read side: shapes the aggregates do not model.</summary>
public interface IRunQueries
{
    Task<RunStatusView?> GetStatusAsync(Guid runId, CancellationToken cancellationToken);
    Task<RunReportView?> GetReportAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RunEventView>> GetEventsAsync(Guid runId, long afterSequence, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> FindRunsWithExpiredLeasesAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);
}
