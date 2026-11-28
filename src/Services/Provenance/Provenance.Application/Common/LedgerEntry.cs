namespace Provenance.Application.Common;

/// <summary>One recorded event, with who caused it and how it ended (empty for entries recorded before audit fields existed).</summary>
public sealed record LedgerEntry(
    long Sequence, Guid MessageId, Guid? RunId, string Type, string PayloadJson, DateTimeOffset RecordedAt,
    string? TraceId = null, Guid? CorrelationId = null, string? Actor = null, string? Outcome = null);
