using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Persistence;

/// <summary>
/// Deletes rows that every <see cref="RetentionRule"/> allows: published outbox rows and old inbox rows by default,
/// plus whatever the service adds. Deletes in small batches, so it never holds long locks.
/// </summary>
public sealed partial class RetentionJob(
    NpgsqlDataSource dataSource,
    IEnumerable<RetentionRule> rules,
    IOptions<RetentionOptions> options,
    IClock clock,
    ILogger<RetentionJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.Value.IntervalHours));
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogRetentionFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Applies every rule once and returns the number of rows deleted per table.</summary>
    public async Task<IReadOnlyDictionary<string, int>> RunOnceAsync(CancellationToken cancellationToken)
    {
        var deleted = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if (!TableName().IsMatch(rule.Table))
            {
                throw new InvalidOperationException($"'{rule.Table}' is not a plain table name.");
            }

            var cutoff = clock.UtcNow - rule.Age;
            var total = 0;
            int batch;
            do
            {
                await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
                batch = await connection.ExecuteAsync(new CommandDefinition(
                    $"DELETE FROM {rule.Table} WHERE ctid IN (SELECT ctid FROM {rule.Table} WHERE {rule.Selection} LIMIT @Limit)",
                    new { Cutoff = cutoff, Limit = options.Value.BatchSize }, cancellationToken: cancellationToken));
                total += batch;
            }
            while (batch == options.Value.BatchSize);

            deleted[rule.Table] = deleted.GetValueOrDefault(rule.Table) + total;
        }

        return deleted;
    }

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex TableName();

    [LoggerMessage(EventId = 1401, Level = LogLevel.Error, Message = "Retention run failed")]
    private static partial void LogRetentionFailed(ILogger logger, Exception exception);
}
