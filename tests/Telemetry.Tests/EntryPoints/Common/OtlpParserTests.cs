using System.Text.Json;
using Telemetry.EntryPoints.Common;

namespace Telemetry.Tests.EntryPoints.Common;

public sealed class OtlpParserTests
{
    [Fact]
    public void Reads_http_spans_and_failed_spans()
    {
        const string json =
            """
            {"resourceSpans":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":"orchestration"}}]},
             "scopeSpans":[{"spans":[
               {"traceId":"t1","spanId":"s1","name":"POST /research-runs","kind":2,"startTimeUnixNano":"1700000000000000000","endTimeUnixNano":"1700000000250000000",
                "attributes":[{"key":"http.request.method","value":{"stringValue":"POST"}},{"key":"http.route","value":{"stringValue":"/research-runs"}},
                              {"key":"http.response.status_code","value":{"intValue":"202"}}]},
               {"traceId":"t1","spanId":"s2","parentSpanId":"s1","name":"GET","kind":"SPAN_KIND_CLIENT","startTimeUnixNano":"1700000000000000000","endTimeUnixNano":"1700000000100000000",
                "attributes":[{"key":"http.request.method","value":{"stringValue":"GET"}},{"key":"url.full","value":{"stringValue":"https://api.example/x"}},
                              {"key":"http.response.status_code","value":{"intValue":502}}],
                "status":{"code":2,"message":"Bad gateway"},
                "events":[{"name":"exception","attributes":[{"key":"exception.type","value":{"stringValue":"HttpRequestException"}},{"key":"exception.message","value":{"stringValue":"502"}}]}]},
               {"traceId":"t1","spanId":"s3","name":"internal","kind":1}
             ]}]}]}
            """;

        var (exchanges, errors) = OtlpParser.ParseTraces(JsonDocument.Parse(json).RootElement);

        Assert.Equal(2, exchanges.Count);
        var inbound = exchanges.Single(e => e.Direction == "inbound");
        Assert.Equal("orchestration", inbound.Service);
        Assert.Equal(202, inbound.StatusCode);
        Assert.Equal(250, inbound.DurationMs, 3);
        Assert.Equal("/research-runs", inbound.Route);
        var outbound = exchanges.Single(e => e.Direction == "outbound");
        Assert.True(outbound.IsError);
        Assert.Equal("s1", outbound.ParentSpanId);

        var error = Assert.Single(errors);
        Assert.Equal("HttpRequestException", error.ExceptionType);
        Assert.Equal("502", error.Message);
    }

    [Fact]
    public void Keeps_only_error_level_logs()
    {
        const string json =
            """
            {"resourceLogs":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":"sources"}}]},
             "scopeLogs":[{"logRecords":[
               {"timeUnixNano":"1700000000000000000","severityNumber":9,"body":{"stringValue":"info"}},
               {"timeUnixNano":"1700000000000000000","severityNumber":17,"body":{"stringValue":"Fetch failed"},"traceId":"t9",
                "attributes":[{"key":"exception.type","value":{"stringValue":"IOException"}}]}
             ]}]}]}
            """;

        var error = Assert.Single(OtlpParser.ParseLogs(JsonDocument.Parse(json).RootElement));
        Assert.Equal("sources", error.Service);
        Assert.Equal("Fetch failed", error.Message);
        Assert.Equal("IOException", error.ExceptionType);
        Assert.Equal("t9", error.TraceId);
    }

    [Fact]
    public void Tolerates_empty_payloads()
    {
        var (exchanges, errors) = OtlpParser.ParseTraces(JsonDocument.Parse("{}").RootElement);
        Assert.Empty(exchanges);
        Assert.Empty(errors);
        Assert.Empty(OtlpParser.ParseLogs(JsonDocument.Parse("{\"resourceLogs\":[]}").RootElement));
    }
}
