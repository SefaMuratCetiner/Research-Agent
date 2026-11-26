namespace Telemetry.Host;

internal static class Otlp
{
    public static bool IsJson(HttpRequest request) =>
        request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ?? false;
}
