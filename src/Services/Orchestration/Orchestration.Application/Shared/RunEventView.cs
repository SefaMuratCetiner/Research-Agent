namespace Orchestration.Application.Shared;

public sealed record RunEventView(long Sequence, string Type, string DataJson, DateTimeOffset OccurredAt);
