using System.Text;
using Dapper;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

/// <summary>
/// Publishes committed outbox rows to RabbitMQ with publisher confirms. Rows are claimed with
/// <c>FOR UPDATE SKIP LOCKED</c>, so several relays never block each other or publish the same row twice at once.
/// </summary>
public sealed partial class OutboxRelay(
    NpgsqlDataSource dataSource,
    RabbitConnection rabbit,
    IClock clock,
    ILogger<OutboxRelay> logger) : BackgroundService
{
    private sealed class OutboxRow
    {
        public Guid Id { get; init; }
        public string Type { get; init; } = default!;
        public string Payload { get; init; } = default!;
        public DateTimeOffset OccurredAt { get; init; }
        public string? TraceParent { get; init; }
        public Guid? CorrelationId { get; init; }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = rabbit.Options;
        while (!stoppingToken.IsCancellationRequested)
        {
            int published;
            try
            {
                published = await PublishBatchAsync(options, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogRelayFailed(logger, ex);
                published = 0;
            }

            if (published == 0)
            {
                await Task.Delay(options.OutboxPollMilliseconds, stoppingToken);
            }
        }
    }

    public async Task<int> PublishBatchAsync(MessagingOptions options, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<OutboxRow>(new CommandDefinition(
            """
            SELECT id, type, payload::text AS payload, occurred_at AS occurredat, trace_parent AS traceparent, correlation_id AS correlationid
            FROM outbox WHERE published_at IS NULL
            ORDER BY occurred_at
            LIMIT @Limit
            FOR UPDATE SKIP LOCKED
            """, new { Limit = options.OutboxBatchSize }, transaction, cancellationToken: cancellationToken))).ToList();

        if (rows.Count == 0)
        {
            return 0;
        }

        var amqp = await rabbit.GetAsync(cancellationToken);
        await using var channel = await amqp.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        foreach (var row in rows)
        {
            var properties = new BasicProperties
            {
                MessageId = row.Id.ToString(),
                Type = row.Type,
                ContentType = "application/json",
                Persistent = true,
                CorrelationId = row.CorrelationId?.ToString(),
                Timestamp = new AmqpTimestamp(row.OccurredAt.ToUnixTimeSeconds()),
                Headers = new Dictionary<string, object?>(),
            };
            if (row.TraceParent is not null)
            {
                properties.Headers["traceparent"] = row.TraceParent;
            }

            using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            publishTimeout.CancelAfter(options.PublishTimeout);
            await channel.BasicPublishAsync(options.Exchange, row.Type, mandatory: false, properties,
                Encoding.UTF8.GetBytes(row.Payload), publishTimeout.Token);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE outbox SET published_at = @Now, attempts = attempts + 1 WHERE id = ANY(@Ids)",
            new { Now = clock.UtcNow, Ids = rows.Select(r => r.Id).ToArray() }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return rows.Count;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox relay failed; retrying")]
    private static partial void LogRelayFailed(ILogger logger, Exception exception);
}
