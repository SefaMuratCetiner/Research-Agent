using Orchestration.Domain;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Abstractions;

/// <summary>Loads and saves whole <see cref="ResearchRun"/> aggregates inside the current unit of work.</summary>
public interface IResearchRunRepository
{
    Task<ResearchRun?> GetAsync(Guid runId, CancellationToken cancellationToken);
    Task<ResearchRun?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Inserts a new run or updates an existing one if storage still holds the loaded version.</summary>
    Task<Result> SaveAsync(ResearchRun run, CancellationToken cancellationToken);
}

/// <summary>Appends progress events that the SSE stream replays in order.</summary>
public interface IRunEventLog
{
    Task AppendAsync(Guid runId, string type, object data, CancellationToken cancellationToken);
}

/// <summary>Read side: shapes the aggregates do not model.</summary>
public interface IRunQueries
{
    Task<RunStatusView?> GetStatusAsync(Guid runId, CancellationToken cancellationToken);
    Task<RunReportView?> GetReportAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RunEventView>> GetEventsAsync(Guid runId, long afterSequence, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> FindRunsWithExpiredLeasesAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);
}

public sealed record RunStatusView(
    Guid RunId,
    string Question,
    string Status,
    decimal BudgetUsd,
    decimal SpentUsd,
    decimal ReservedUsd,
    int Findings,
    int CitableFindings,
    IReadOnlyList<StepView> Steps,
    string? FailureCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt);

public sealed record StepView(Guid StepId, string Role, string Status, int Attempt, string? SubQuestion, decimal ReservedUsd, decimal ChargedUsd, string? ErrorCode);

public sealed record RunReportView(Guid RunId, string Status, string ReportJson);

public sealed record RunEventView(long Sequence, string Type, string DataJson, DateTimeOffset OccurredAt);

/// <summary>Wakes SSE streams when a run gets a new event, so they read the log instead of polling it.</summary>
public interface IRunEventSignal
{
    /// <summary>Completes when the run gets a new event or the timeout passes, whichever is first.</summary>
    Task WaitAsync(Guid runId, TimeSpan timeout, CancellationToken cancellationToken);
}
