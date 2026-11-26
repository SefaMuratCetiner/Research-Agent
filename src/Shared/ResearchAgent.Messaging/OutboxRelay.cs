using System.Diagnostics;
using System.Text;
using Dapper;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

/// <summary>
/// Publishes committed outbox rows to RabbitMQ as mandatory messages with publisher confirms. Rows are claimed with
/// <c>FOR UPDATE SKIP LOCKED</c>, so several relays never block each other or publish the same row twice at once. A row
/// the broker refuses backs off and is parked after <see cref="MessagingOptions.MaxPublishAttempts"/>.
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
        public string? Actor { get; init; }
        public int Attempts { get; init; }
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
        var now = clock.UtcNow;

        // A row that failed waits 2^attempts seconds (at most MaxPublishBackoffSeconds) before the next try, so one bad
        // row neither spins nor holds back the rows behind it.
        var rows = (await connection.QueryAsync<OutboxRow>(new CommandDefinition(
            """
            SELECT id, type, payload::text AS payload, occurred_at AS occurredat, trace_parent AS traceparent,
                   correlation_id AS correlationid, actor, attempts
            FROM outbox
            WHERE published_at IS NULL AND parked_at IS NULL
              AND (last_attempt_at IS NULL
                   OR last_attempt_at <= @Now - make_interval(secs => LEAST(power(2, attempts), @MaxBackoff)))
            ORDER BY occurred_at
            LIMIT @Limit
            FOR UPDATE SKIP LOCKED
            """, new { Limit = options.OutboxBatchSize, Now = now, MaxBackoff = options.MaxPublishBackoffSeconds },
            transaction, cancellationToken: cancellationToken))).ToList();

        if (rows.Count == 0)
        {
            return 0;
        }

        var amqp = await rabbit.GetAsync(cancellationToken);
        await using var channel = await amqp.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        var published = new List<Guid>(rows.Count);
        foreach (var row in rows)
        {
            var failure = await PublishAsync(channel, options, row, cancellationToken);
            if (failure is null)
            {
                published.Add(row.Id);
                continue;
            }

            // The broker refused this row (no queue bound to its routing key, or a nack). Record it and move on; after
            // MaxPublishAttempts the row is parked for a person to look at.
            var attempts = row.Attempts + 1;
            LogPublishRefused(logger, row.Type, row.Id, attempts, failure);
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE outbox SET attempts = @Attempts, last_attempt_at = @Now, last_error = @Error,
                                  parked_at = CASE WHEN @Attempts >= @MaxAttempts THEN @Now ELSE NULL END
                WHERE id = @Id
                """,
                new { row.Id, Attempts = attempts, Now = now, Error = Truncate(failure.Message), MaxAttempts = options.MaxPublishAttempts },
                transaction, cancellationToken: cancellationToken));
        }

        if (published.Count > 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE outbox SET published_at = @Now, attempts = attempts + 1, last_attempt_at = @Now WHERE id = ANY(@Ids)",
                new { Now = now, Ids = published.ToArray() }, transaction, cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return published.Count;
    }

    /// <summary>
    /// Publishes one row as mandatory, so a message that no queue would receive comes back as an error instead of
    /// being dropped. Returns the broker's refusal, or <c>null</c> once the broker confirmed the message. A lost
    /// connection or a timeout is thrown: the batch rolls back and every row is tried again on the next poll.
    /// </summary>
    private static async Task<PublishException?> PublishAsync(IChannel channel, MessagingOptions options, OutboxRow row, CancellationToken cancellationToken)
    {
        using var activity = MessageConsumer.ActivitySource.StartActivity(
            $"send {row.Type}", ActivityKind.Producer, row.TraceParent);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.operation.type", "send");
        activity?.SetTag("messaging.destination.name", options.Exchange);
        activity?.SetTag("messaging.rabbitmq.destination.routing_key", row.Type);
        activity?.SetTag("messaging.message.id", row.Id.ToString());
        activity?.SetTag("researchagent.correlation_id", row.CorrelationId?.ToString());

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

        // The consumer continues the producer's trace: the send span when it is recorded, the original one otherwise.
        if ((activity?.Id ?? row.TraceParent) is { } traceParent)
        {
            properties.Headers["traceparent"] = traceParent;
        }

        if (row.Actor is not null)
        {
            properties.Headers[MessageConsumer.ActorHeader] = row.Actor;
        }

        using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        publishTimeout.CancelAfter(options.PublishTimeout);
        try
        {
            await channel.BasicPublishAsync(options.Exchange, row.Type, mandatory: true, properties,
                Encoding.UTF8.GetBytes(row.Payload), publishTimeout.Token);
            return null;
        }
        catch (PublishException ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.IsReturn ? "unroutable" : "nack");
            activity?.AddException(ex);
            return ex;
        }
    }

    private static string Truncate(string value) => value.Length <= 1000 ? value : value[..1000];

    [LoggerMessage(EventId = 1201, Level = LogLevel.Error, Message = "Publishing {MessageType} {MessageId} was refused on attempt {Attempt}")]
    private static partial void LogPublishRefused(ILogger logger, string messageType, Guid messageId, int attempt, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox relay failed; retrying")]
    private static partial void LogRelayFailed(ILogger logger, Exception exception);
}
