using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orchestration.Application.Features.RecoverExpiredLeases;
using ResearchAgent.Application.Abstractions;

namespace Orchestration.EntryPoints.Jobs;

public sealed class LeaseRecoveryOptions
{
    public const string SectionName = "Orchestration:LeaseRecovery";
    public int IntervalSeconds { get; set; } = 30;
    public int BatchSize { get; set; } = 50;
}

/// <summary>
/// The crash-recovery loop. Steps whose lease ran out (the worker died or the message was lost) are sent again with
/// a new attempt number. A worker that resumes a step it already started replays its cached model calls for free.
/// </summary>
public sealed partial class LeaseRecoveryJob(
    IServiceScopeFactory scopes,
    LeaseRecoveryOptions options,
    ILogger<LeaseRecoveryJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.IntervalSeconds));
        do
        {
            try
            {
                await RecoverOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogSweepFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<int> RecoverOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> runIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var found = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new FindRunsWithExpiredLeasesQuery(options.BatchSize), cancellationToken);
            if (found.IsFailure)
            {
                return 0;
            }

            runIds = found.Value;
        }

        var redispatched = 0;
        foreach (var runId in runIds)
        {
            // One scope and transaction per run, so one bad run does not hold back the others.
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new RecoverRunLeasesCommand(runId), cancellationToken);
            if (result.IsSuccess)
            {
                redispatched += result.Value;
                if (result.Value > 0)
                {
                    LogRedispatched(logger, result.Value, runId);
                }
            }
            else
            {
                LogRecoveryFailed(logger, runId, result.Error.Code);
            }
        }

        return redispatched;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent {Count} expired step(s) of run {RunId} again.")]
    private static partial void LogRedispatched(ILogger logger, int count, Guid runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lease recovery for run {RunId} failed with {ErrorCode}.")]
    private static partial void LogRecoveryFailed(ILogger logger, Guid runId, string errorCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lease recovery sweep failed.")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);
}
