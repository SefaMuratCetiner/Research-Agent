using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Application.Abstractions.Correlation;

namespace ResearchAgent.Web;

/// <summary>
/// Reads the caller's <c>X-Correlation-Id</c>, or starts a new one, puts it in the request's
/// <see cref="ICorrelationContext"/> and echoes it on the response.
/// </summary>
public static class CorrelationHttp
{
    public const string HeaderName = "X-Correlation-Id";

    public static async Task Middleware(HttpContext context, RequestDelegate next)
    {
        var correlationId = Guid.TryParse(context.Request.Headers[HeaderName], out var given) ? given : Guid.CreateVersion7();
        context.RequestServices.GetService<CorrelationContext>()?.Set(correlationId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId.ToString();
            return Task.CompletedTask;
        });
        await next(context);
    }
}
