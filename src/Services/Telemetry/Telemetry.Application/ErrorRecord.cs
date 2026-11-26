namespace Telemetry.Application;

/// <summary>An error: a failed span or a log record at error level or above.</summary>
public sealed record ErrorRecord(
    string Service, string? TraceId, string? SpanId, string Source, string Message, string? ExceptionType, string? StackTrace,
    DateTimeOffset OccurredAt);
