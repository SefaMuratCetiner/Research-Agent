using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResearchAgent.Application.Abstractions.Callers;
using ResearchAgent.Application.Abstractions.Correlation;

namespace ResearchAgent.Web;

/// <summary>
/// Reads the caller's <c>X-Correlation-Id</c>, or starts a new one, puts it in the request's
/// <see cref="ICorrelationContext"/>, on the request span and in the log scope, and echoes it on the response. Also
/// takes who is calling from the gateway's <c>X-Caller-Id</c> header, so outbox rows and audit entries can name them.
/// </summary>
public static class CorrelationHttp
{
    public const string HeaderName = "X-Correlation-Id";
    public const string CallerHeaderName = "X-Caller-Id";

    public static async Task Middleware(HttpContext context, RequestDelegate next)
    {
        var correlationId = Guid.TryParse(context.Request.Headers[HeaderName], out var given) ? given : Guid.CreateVersion7();
        context.RequestServices.GetService<CorrelationContext>()?.Set(correlationId);
        var caller = CallerContext.Normalize(context.Request.Headers[CallerHeaderName]) ?? CallerContext.Anonymous;
        context.RequestServices.GetService<CallerContext>()?.Set(caller);

        Activity.Current?.SetTag("researchagent.correlation_id", correlationId.ToString());
        Activity.Current?.SetTag("enduser.id", caller);

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId.ToString();
            return Task.CompletedTask;
        });

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CorrelationHttp).FullName!);
        using (logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = correlationId, ["CallerId"] = caller }))
        {
            await next(context);
        }
    }
}
