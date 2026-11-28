using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using ResearchAgent.Application.Abstractions.Callers;
using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Persistence;

namespace ResearchAgent.Messaging;

/// <summary>
/// Consumes this service's queue. Each delivery runs in its own DI scope and unit of work; the inbox row is written in
/// the handler's transaction, so a redelivered message is skipped. Failures go through delay queues, then the
/// dead-letter queue with the reason. A poison message never blocks the queue.
/// </summary>
public sealed partial class MessageConsumer(
    RabbitConnection rabbit,
    ConsumerRegistry registry,
    IServiceScopeFactory scopeFactory,
    NpgsqlDataSource dataSource,
    ILogger<MessageConsumer> logger) : BackgroundService
{
    public static readonly ActivitySource ActivitySource = new("ResearchAgent.Messaging");
    private IChannel? _channel;

    public static string QueueName(MessagingOptions options) => options.ServiceName;
    public static string RetryQueueName(MessagingOptions options, int attempt) => $"{options.ServiceName}.retry.{attempt}";
    public static string DeadLetterQueueName(MessagingOptions options) => $"{options.ServiceName}.dlq";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (registry.RoutingKeys.Count == 0)
        {
            return;
        }

        var options = rabbit.Options;
        var connection = await rabbit.GetAsync(stoppingToken);
        // Prefetch deliveries run in parallel on this channel (RabbitMQ.Client defaults to one at a time), and retry
        // and dead-letter copies are confirmed by the broker before the original is acknowledged.
        _channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true,
                consumerDispatchConcurrency: options.Prefetch),
            stoppingToken);
        await DeclareTopologyAsync(_channel, options, registry.RoutingKeys, stoppingToken);
        await _channel.BasicQosAsync(0, options.Prefetch, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(delivery, options, stoppingToken);
        await _channel.BasicConsumeAsync(QueueName(options), autoAck: false, consumer, stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    public static async Task DeclareTopologyAsync(IChannel channel, MessagingOptions options, IEnumerable<string> routingKeys, CancellationToken ct)
    {
        var queue = QueueName(options);
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        foreach (var key in routingKeys)
        {
            await channel.QueueBindAsync(queue, options.Exchange, key, cancellationToken: ct);
        }

        for (var i = 0; i < options.RetryDelaysSeconds.Length; i++)
        {
            await channel.QueueDeclareAsync(RetryQueueName(options, i + 1), durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object?>
                {
                    ["x-message-ttl"] = options.RetryDelaysSeconds[i] * 1000,
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = queue,
                },
                cancellationToken: ct);
        }

        await channel.QueueDeclareAsync(DeadLetterQueueName(options), durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
    }

    private async Task OnReceivedAsync(BasicDeliverEventArgs delivery, MessagingOptions options, CancellationToken stoppingToken)
    {
        var channel = _channel!;
        var type = delivery.BasicProperties.Type ?? delivery.RoutingKey;
        var attempt = ReadAttempt(delivery.BasicProperties);
        var parent = ReadHeader(delivery.BasicProperties, "traceparent");
        using var activity = ActivitySource.StartActivity($"consume {type}", ActivityKind.Consumer, parent);
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.operation.type", "process");
        activity?.SetTag("messaging.destination.name", QueueName(options));
        activity?.SetTag("messaging.message.id", delivery.BasicProperties.MessageId);
        activity?.SetTag("messaging.rabbitmq.destination.routing_key", delivery.RoutingKey);
        activity?.SetTag("researchagent.message.type", type);
        activity?.SetTag("researchagent.correlation_id", delivery.BasicProperties.CorrelationId);
        using var logScope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = delivery.BasicProperties.MessageId,
            ["MessageType"] = type,
            ["CorrelationId"] = delivery.BasicProperties.CorrelationId,
        });

        DeliveryOutcome outcome;
        string? reason = null;
        try
        {
            if (!Guid.TryParse(delivery.BasicProperties.MessageId, out var messageId))
            {
                throw new InvalidDataException("Message has no valid message id.");
            }

            if (await AlreadyProcessedAsync(messageId, options.ServiceName, stoppingToken))
            {
                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                return;
            }

            if (!registry.TryGet(type, out var handler))
            {
                outcome = DeliveryOutcome.DeadLetter;
                reason = $"No handler for message type '{type}'.";
            }
            else if (!TryDeserialize(type, delivery.Body, out var message, out var poison))
            {
                // A body that cannot be read never will be: dead-letter it at once instead of retrying.
                outcome = DeliveryOutcome.DeadLetter;
                reason = poison;
            }
            else
            {
                Guid? correlationId = Guid.TryParse(delivery.BasicProperties.CorrelationId, out var c) ? c : null;
                var actor = ReadHeader(delivery.BasicProperties, ActorHeader);
                await using var scope = scopeFactory.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<CorrelationContext>().Set(correlationId);
                scope.ServiceProvider.GetRequiredService<CallerContext>().Set(actor);
                var unitOfWork = scope.ServiceProvider.GetRequiredService<UnitOfWork>();
                unitOfWork.RecordProcessed(messageId, options.ServiceName);
                var result = await handler(scope.ServiceProvider, message, new MessageContext(messageId, type, attempt, correlationId, actor, activity?.TraceId.ToString(), LastDelivery: attempt > options.RetryDelaysSeconds.Length), stoppingToken);
                outcome = DeliveryPolicy.For(result);
                if (outcome == DeliveryOutcome.Acknowledge)
                {
                    await unitOfWork.CommitAsync(stoppingToken);
                    if (result.IsFailure)
                    {
                        LogExpectedFailure(logger, type, result.Error.Code, result.Error.Message);
                    }
                }
                else
                {
                    await unitOfWork.RollbackAsync(stoppingToken);
                    reason = $"{result.Error.Code}: {result.Error.Message}";
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return; // Not acknowledged: the broker redelivers after restart.
        }
        catch (Exception ex)
        {
            LogHandlerFailed(logger, ex, type, attempt);
            outcome = DeliveryOutcome.Retry;
            reason = ex.GetType().Name + ": " + ex.Message;
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            activity?.AddException(ex);
        }

        if (outcome == DeliveryOutcome.Retry && attempt > options.RetryDelaysSeconds.Length)
        {
            outcome = DeliveryOutcome.DeadLetter;
        }

        if (outcome != DeliveryOutcome.Acknowledge)
        {
            var target = outcome == DeliveryOutcome.Retry ? RetryQueueName(options, attempt) : DeadLetterQueueName(options);
            var properties = new BasicProperties(delivery.BasicProperties)
            {
                Headers = new Dictionary<string, object?>(delivery.BasicProperties.Headers ?? new Dictionary<string, object?>())
                {
                    ["x-attempt"] = attempt + 1,
                    ["x-failure-reason"] = reason,
                },
            };
            using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            publishTimeout.CancelAfter(options.PublishTimeout);
            await channel.BasicPublishAsync(string.Empty, target, mandatory: false, properties, delivery.Body, publishTimeout.Token);
            if (outcome == DeliveryOutcome.DeadLetter)
            {
                LogDeadLettered(logger, type, reason ?? "unknown");
            }
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
    }

    /// <summary>The AMQP header that carries who caused the message, copied from the outbox row.</summary>
    public const string ActorHeader = "x-actor";

    private static bool TryDeserialize(string type, ReadOnlyMemory<byte> body, out IIntegrationMessage message, out string? reason)
    {
        try
        {
            message = MessageSerializer.Deserialize(type, body.Span);
            reason = null;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            message = null!;
            reason = $"Unreadable body: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private async Task<bool> AlreadyProcessedAsync(Guid messageId, string consumer, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM inbox WHERE message_id = @MessageId AND consumer = @Consumer)",
            new { MessageId = messageId, Consumer = consumer }, cancellationToken: ct));
    }

    private static int ReadAttempt(IReadOnlyBasicProperties properties) =>
        properties.Headers?.TryGetValue("x-attempt", out var value) == true && value is int i ? i : 1;

    private static string? ReadHeader(IReadOnlyBasicProperties properties, string name) =>
        properties.Headers?.TryGetValue(name, out var value) == true
            ? value switch { byte[] bytes => Encoding.UTF8.GetString(bytes), string s => s, _ => null }
            : null;

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Message {Type} ended with expected failure {Code}: {Reason}")]
    private static partial void LogExpectedFailure(ILogger logger, string type, string code, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Handler for {Type} failed on attempt {Attempt}")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception, string type, int attempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Message {Type} moved to the dead-letter queue: {Reason}")]
    private static partial void LogDeadLettered(ILogger logger, string type, string reason);
}
