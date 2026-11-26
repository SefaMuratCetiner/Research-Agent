using System.Globalization;
using System.Text.Json;

namespace Telemetry.Application;

/// <summary>One HTTP exchange: an incoming request a service served, or an outgoing call it made.</summary>
public sealed record HttpExchange(
    string TraceId, string SpanId, string? ParentSpanId, string Service, string Direction, string Method, string? Route, string? Url,
    int? StatusCode, double DurationMs, DateTimeOffset StartedAt, bool IsError, string? ErrorType);

/// <summary>An error: a failed span or a log record at error level or above.</summary>
public sealed record ErrorRecord(
    string Service, string? TraceId, string? SpanId, string Source, string Message, string? ExceptionType, string? StackTrace,
    DateTimeOffset OccurredAt);

public interface ITelemetryStore
{
    Task SaveAsync(IReadOnlyList<HttpExchange> exchanges, IReadOnlyList<ErrorRecord> errors, CancellationToken cancellationToken);
}

/// <summary>
/// Reads OTLP/HTTP JSON (the protobuf JSON mapping: enums as integers, 64-bit numbers as strings). Only HTTP spans
/// and errors are kept; Elasticsearch holds the full logs.
/// </summary>
public static class OtlpParser
{
    private const int SpanKindServer = 2;
    private const int SpanKindClient = 3;
    private const int StatusError = 2;
    private const int SeverityError = 17;

    public static (IReadOnlyList<HttpExchange> Exchanges, IReadOnlyList<ErrorRecord> Errors) ParseTraces(JsonElement root)
    {
        var exchanges = new List<HttpExchange>();
        var errors = new List<ErrorRecord>();
        foreach (var resource in Array(root, "resourceSpans"))
        {
            var service = ServiceName(resource);
            foreach (var scope in Array(resource, "scopeSpans"))
            {
                foreach (var span in Array(scope, "spans"))
                {
                    var attributes = Attributes(span);
                    var kind = Int(span, "kind", SpanKindNames);
                    var status = span.TryGetProperty("status", out var s) ? Int(s, "code", StatusNames) : 0;
                    var statusMessage = s.ValueKind == JsonValueKind.Object && s.TryGetProperty("message", out var m) ? m.GetString() : null;
                    var traceId = Str(span, "traceId") ?? string.Empty;
                    var spanId = Str(span, "spanId") ?? string.Empty;
                    var start = Nanos(span, "startTimeUnixNano");
                    var end = Nanos(span, "endTimeUnixNano");
                    var method = Get(attributes, "http.request.method") ?? Get(attributes, "http.method");

                    if (method is not null && kind is SpanKindServer or SpanKindClient)
                    {
                        var statusCode = int.TryParse(Get(attributes, "http.response.status_code") ?? Get(attributes, "http.status_code"),
                            NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) ? code : (int?)null;
                        exchanges.Add(new HttpExchange(
                            traceId, spanId, Str(span, "parentSpanId") is { Length: > 0 } p ? p : null, service,
                            kind == SpanKindServer ? "inbound" : "outbound", method,
                            Get(attributes, "http.route"),
                            Get(attributes, "url.full") ?? Get(attributes, "url.path") ?? Get(attributes, "http.url") ?? Get(attributes, "http.target"),
                            statusCode, Math.Max(0, (end - start).TotalMilliseconds), start,
                            status == StatusError || statusCode >= 500, Get(attributes, "error.type")));
                    }

                    if (status == StatusError)
                    {
                        var exception = ExceptionEvent(span);
                        errors.Add(new ErrorRecord(service, traceId, spanId, "span",
                            exception?.Message ?? statusMessage ?? Str(span, "name") ?? "error",
                            exception?.Type ?? Get(attributes, "error.type"), exception?.StackTrace, end == DateTimeOffset.UnixEpoch ? start : end));
                    }
                }
            }
        }

        return (exchanges, errors);
    }

    public static IReadOnlyList<ErrorRecord> ParseLogs(JsonElement root)
    {
        var errors = new List<ErrorRecord>();
        foreach (var resource in Array(root, "resourceLogs"))
        {
            var service = ServiceName(resource);
            foreach (var scope in Array(resource, "scopeLogs"))
            {
                foreach (var log in Array(scope, "logRecords"))
                {
                    if (Int(log, "severityNumber", null) < SeverityError)
                    {
                        continue;
                    }

                    var attributes = Attributes(log);
                    var body = log.TryGetProperty("body", out var b) ? AnyValue(b) : null;
                    var time = Nanos(log, "timeUnixNano");
                    errors.Add(new ErrorRecord(service, NullIfEmpty(Str(log, "traceId")), NullIfEmpty(Str(log, "spanId")), "log",
                        body ?? Get(attributes, "exception.message") ?? "error",
                        Get(attributes, "exception.type"), Get(attributes, "exception.stacktrace"),
                        time == DateTimeOffset.UnixEpoch ? Nanos(log, "observedTimeUnixNano") : time));
                }
            }
        }

        return errors;
    }

    private static readonly Dictionary<string, int> SpanKindNames = new(StringComparer.Ordinal)
    {
        ["SPAN_KIND_INTERNAL"] = 1, ["SPAN_KIND_SERVER"] = 2, ["SPAN_KIND_CLIENT"] = 3, ["SPAN_KIND_PRODUCER"] = 4, ["SPAN_KIND_CONSUMER"] = 5,
    };

    private static readonly Dictionary<string, int> StatusNames = new(StringComparer.Ordinal)
    {
        ["STATUS_CODE_UNSET"] = 0, ["STATUS_CODE_OK"] = 1, ["STATUS_CODE_ERROR"] = 2,
    };

    private static (string? Type, string? Message, string? StackTrace)? ExceptionEvent(JsonElement span)
    {
        foreach (var e in Array(span, "events"))
        {
            if (Str(e, "name") == "exception")
            {
                var a = Attributes(e);
                return (Get(a, "exception.type"), Get(a, "exception.message"), Get(a, "exception.stacktrace"));
            }
        }

        return null;
    }

    private static string ServiceName(JsonElement resource) =>
        resource.TryGetProperty("resource", out var r) ? Get(Attributes(r), "service.name") ?? "unknown" : "unknown";

    private static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];

    private static Dictionary<string, string?> Attributes(JsonElement element)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var attribute in Array(element, "attributes"))
        {
            if (Str(attribute, "key") is { } key && attribute.TryGetProperty("value", out var value))
            {
                result[key] = AnyValue(value);
            }
        }

        return result;
    }

    private static string? AnyValue(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return value.ToString();
        }

        foreach (var property in value.EnumerateObject())
        {
            return property.Name switch
            {
                "stringValue" => property.Value.GetString(),
                "intValue" or "doubleValue" or "boolValue" => property.Value.ToString(),
                _ => property.Value.GetRawText(),
            };
        }

        return null;
    }

    private static string? Get(Dictionary<string, string?> attributes, string key) => attributes.TryGetValue(key, out var v) ? v : null;

    private static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static int Int(JsonElement element, string name, Dictionary<string, int>? names)
    {
        if (!element.TryGetProperty(name, out var v))
        {
            return 0;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetInt32(),
            JsonValueKind.String when names is not null && names.TryGetValue(v.GetString()!, out var n) => n,
            JsonValueKind.String when int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) => i,
            _ => 0,
        };
    }

    private static DateTimeOffset Nanos(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var v))
        {
            return DateTimeOffset.UnixEpoch;
        }

        var nanos = v.ValueKind == JsonValueKind.Number ? v.GetUInt64()
            : ulong.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0UL;
        return DateTimeOffset.UnixEpoch.AddTicks((long)(nanos / 100));
    }
}
