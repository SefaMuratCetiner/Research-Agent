using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Orchestration.Application.Abstractions;

namespace Orchestration.Adapters;

/// <summary>
/// One LISTEN connection on the <c>run_events</c> channel per process. Waiters for a run are released when the
/// trigger notifies. If the connection drops, waiters fall back to their timeout and the listener reconnects.
/// </summary>
public sealed partial class RunEventSignal(NpgsqlDataSource dataSource, ILogger<RunEventSignal> logger)
    : BackgroundService, IRunEventSignal
{
    public const string Channel = "run_events";
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _waiters = new();

    public async Task WaitAsync(Guid runId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var waiter = _waiters.GetOrAdd(runId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        try
        {
            await waiter.Task.WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            // Expected: the caller reads the log anyway.
        }
    }

    internal void Notify(Guid runId)
    {
        if (_waiters.TryRemove(runId, out var waiter))
        {
            waiter.TrySetResult();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await dataSource.OpenConnectionAsync(stoppingToken);
                connection.Notification += (_, e) =>
                {
                    if (Guid.TryParse(e.Payload, out var runId))
                    {
                        Notify(runId);
                    }
                };
                await using (var command = new NpgsqlCommand($"LISTEN {Channel}", connection))
                {
                    await command.ExecuteNonQueryAsync(stoppingToken);
                }

                while (!stoppingToken.IsCancellationRequested)
                {
                    await connection.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or IOException)
            {
                LogListenFailed(logger, ex);
                ReleaseAll();
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    private void ReleaseAll()
    {
        foreach (var runId in _waiters.Keys)
        {
            Notify(runId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Listening for run events failed; reconnecting.")]
    private static partial void LogListenFailed(ILogger logger, Exception exception);
}
