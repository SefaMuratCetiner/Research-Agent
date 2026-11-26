using RabbitMQ.Client;

namespace ResearchAgent.Messaging;

/// <summary>Moves messages from this service's dead-letter queue back to its main queue, resetting the attempt count.</summary>
public sealed class DeadLetterReplayer(RabbitConnection rabbit)
{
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
