using System.ComponentModel.DataAnnotations;

namespace ResearchAgent.Messaging;

public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>AMQP URI. Aspire supplies it as the <c>rabbitmq</c> connection string.</summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    [Required]
    public string Exchange { get; set; } = "researchagent";

    /// <summary>Name prefix of this service's queues, such as <c>orchestration</c>.</summary>
    [Required]
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Delays before each retry. After the last one the message goes to the dead-letter queue.</summary>
    [MinLength(1)]
    public int[] RetryDelaysSeconds { get; set; } = [5, 30, 120];

    [Range(1, 256)]
    public ushort Prefetch { get; set; } = 8;

    [Range(1, 1000)]
    public int OutboxBatchSize { get; set; } = 50;

    [Range(50, 60_000)]
    public int OutboxPollMilliseconds { get; set; } = 500;

    /// <summary>
    /// How long one publish may wait, including the broker's confirmation. A publish that times out leaves its outbox
    /// row unpublished, so the relay sends it again on the next poll.
    /// </summary>
    [Range(1, 300)]
    public int PublishTimeoutSeconds { get; set; } = 10;

    public TimeSpan PublishTimeout => TimeSpan.FromSeconds(PublishTimeoutSeconds);

    /// <summary>Refusals of one outbox row (unroutable or nacked) before it is parked for a person to look at.</summary>
    [Range(1, 100)]
    public int MaxPublishAttempts { get; set; } = 20;

    /// <summary>Longest wait between two tries of a refused row; the wait doubles from 2 s up to this.</summary>
    [Range(1, 3600)]
    public int MaxPublishBackoffSeconds { get; set; } = 300;
}
