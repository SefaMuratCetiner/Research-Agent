namespace Orchestration.Application.Common;

public sealed record RunEventView(long Sequence, string Type, string DataJson, DateTimeOffset OccurredAt);
