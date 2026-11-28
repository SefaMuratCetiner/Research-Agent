using Microsoft.AspNetCore.Http;

namespace Telemetry.EntryPoints.Common;

internal static class Otlp
{
    public static bool IsJson(HttpRequest request) =>
        request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ?? false;
}
