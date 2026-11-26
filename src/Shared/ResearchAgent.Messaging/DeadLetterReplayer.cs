using RabbitMQ.Client;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Operations;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

/// <summary>Moves messages from this service's dead-letter queue back to its main queue, resetting the attempt count.</summary>
public sealed class DeadLetterReplayer(RabbitConnection rabbit)
{
    /// <summary>
    /// Replays up to <paramref name="maxMessages"/> dead letters and records who did it: a
    /// <see cref="DeadLettersReplayedV1"/> goes out through the outbox for Provenance to audit.
    /// </summary>
    public async Task<DeadLetterReplayResult> ReplayAndRecordAsync(
        int maxMessages, IOutbox outbox, IUnitOfWork unitOfWork, ICurrentCaller caller, IClock clock, CancellationToken cancellationToken)
    {
        var replayed = await ReplayAsync(maxMessages, cancellationToken);
        var service = rabbit.Options.ServiceName;
        outbox.Enqueue(new DeadLettersReplayedV1(service, replayed, caller.CallerId, clock.UtcNow));
        await unitOfWork.CommitAsync(cancellationToken);
        return new DeadLetterReplayResult(service, replayed);
    }

    public async Task<int> ReplayAsync(int maxMessages, CancellationToken cancellationToken)
    {
        var options = rabbit.Options;
        var connection = await rabbit.GetAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        var replayed = 0;
        while (replayed < maxMessages)
        {
            var result = await channel.BasicGetAsync(MessageConsumer.DeadLetterQueueName(options), autoAck: false, cancellationToken);
            if (result is null)
            {
                break;
            }

            var headers = new Dictionary<string, object?>(result.BasicProperties.Headers ?? new Dictionary<string, object?>());
            headers.Remove("x-attempt");
            var properties = new BasicProperties(result.BasicProperties) { Headers = headers };
            using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            publishTimeout.CancelAfter(options.PublishTimeout);
            await channel.BasicPublishAsync(string.Empty, MessageConsumer.QueueName(options), mandatory: false, properties, result.Body, publishTimeout.Token);
            await channel.BasicAckAsync(result.DeliveryTag, false, cancellationToken);
            replayed++;
        }

        return replayed;
    }
}
