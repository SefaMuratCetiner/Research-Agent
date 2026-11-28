using System.ComponentModel.DataAnnotations;

namespace ResearchAgent.Persistence;

/// <summary>Configuration section <c>Retention</c>: how long handled messages are kept.</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>Days a published outbox row is kept, for debugging. Unpublished and parked rows are never deleted.</summary>
    [Range(1, 365)]
    public int OutboxDays { get; set; } = 7;

    /// <summary>
    /// Days an inbox row is kept. Must be longer than any redelivery can take, including a dead letter replayed by
    /// hand, or a replayed message would be applied twice.
    /// </summary>
    [Range(7, 3650)]
    public int InboxDays { get; set; } = 30;

    [Range(1, 168)]
    public int IntervalHours { get; set; } = 1;

    [Range(100, 100_000)]
    public int BatchSize { get; set; } = 1000;
}
