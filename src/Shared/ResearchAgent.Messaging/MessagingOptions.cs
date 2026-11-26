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
}
