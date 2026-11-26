namespace Provenance.Application.Shared;

public sealed record LedgerEntry(long Sequence, Guid MessageId, Guid? RunId, string Type, string PayloadJson, DateTimeOffset RecordedAt);
