namespace Telemetry.Application;

/// <summary>One HTTP exchange: an incoming request a service served, or an outgoing call it made.</summary>
public sealed record HttpExchange(
    string TraceId, string SpanId, string? ParentSpanId, string Service, string Direction, string Method, string? Route, string? Url,
    int? StatusCode, double DurationMs, DateTimeOffset StartedAt, bool IsError, string? ErrorType);
