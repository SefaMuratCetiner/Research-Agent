using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Web;

/// <summary>Translates expected failures to problem details with the error code and the trace id, never internals.</summary>
public static class ResultHttp
{
    public static int StatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static IResult Problem(AppError error) =>
        Results.Problem(
            title: error.Code,
            detail: error.Message,
            statusCode: StatusCode(error.Type),
            extensions: new Dictionary<string, object?>
            {
                ["code"] = error.Code,
                ["traceId"] = Activity.Current?.TraceId.ToString(),
            });

    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : Problem(result.Error);

    public static IResult ToHttp(this Result result, Func<IResult> onSuccess) =>
        result.IsSuccess ? onSuccess() : Problem(result.Error);

    /// <summary>Problem details for every response, and a global handler that hides exception details.</summary>
    public static IServiceCollection AddProblemDetailsDefaults(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
            ctx.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.TraceId.ToString() ?? ctx.HttpContext.TraceIdentifier));
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }

    /// <summary>Correlation id first, so even a failed request echoes it; then the exception handler and status pages.</summary>
    public static WebApplication UseProblemDetailsDefaults(this WebApplication app)
    {
        app.Use(CorrelationHttp.Middleware);
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}
