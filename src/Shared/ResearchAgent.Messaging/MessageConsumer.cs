using System.Diagnostics;
using System.Text;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.Persistence;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

/// <summary>The message types this service consumes and how to dispatch each one.</summary>
public sealed class ConsumerRegistry
{
    private readonly Dictionary<string, Func<IServiceProvider, IIntegrationMessage, MessageContext, CancellationToken, Task<Result>>> _handlers =
        new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> RoutingKeys => _handlers.Keys;

    public void Register<TMessage>()
        where TMessage : IIntegrationMessage =>
        _handlers[typeof(TMessage).Name] = (sp, message, context, ct) =>
            sp.GetRequiredService<IMessageHandler<TMessage>>().HandleAsync((TMessage)message, context, ct);

    public bool TryGet(string type, out Func<IServiceProvider, IIntegrationMessage, MessageContext, CancellationToken, Task<Result>> handler) =>
        _handlers.TryGetValue(type, out handler!);
}

/// <summary>What the consumer does with a delivery after the handler ran.</summary>
public enum DeliveryOutcome
{
    Acknowledge,
    Retry,
    DeadLetter,
}

public static class DeliveryPolicy
{
    /// <summary>Maps an expected failure to acknowledge, retry or dead-letter.</summary>
    public static DeliveryOutcome For(Result result) => result.IsSuccess
        ? DeliveryOutcome.Acknowledge
        : result.Error.Type switch
        {
            ErrorType.NotFound or ErrorType.Conflict or ErrorType.Forbidden => DeliveryOutcome.Acknowledge,
            ErrorType.Validation => DeliveryOutcome.DeadLetter,
            _ => DeliveryOutcome.Retry,
        };
}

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
        _channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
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
            else
            {
                var message = MessageSerializer.Deserialize(type, delivery.Body.Span);
                Guid? correlationId = Guid.TryParse(delivery.BasicProperties.CorrelationId, out var c) ? c : null;
                await using var scope = scopeFactory.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<CorrelationContext>().Set(correlationId);
                var unitOfWork = scope.ServiceProvider.GetRequiredService<UnitOfWork>();
                unitOfWork.RecordProcessed(messageId, options.ServiceName);
                var result = await handler(scope.ServiceProvider, message, new MessageContext(messageId, type, attempt, correlationId), stoppingToken);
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
            activity?.SetStatus(ActivityStatusCode.Error, reason);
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
            await channel.BasicPublishAsync(string.Empty, target, mandatory: false, properties, delivery.Body, stoppingToken);
            if (outcome == DeliveryOutcome.DeadLetter)
            {
                LogDeadLettered(logger, type, reason ?? "unknown");
            }
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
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
