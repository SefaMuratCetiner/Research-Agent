using System.Diagnostics;
using Microsoft.Extensions.Logging;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Behaviors;

public static class Telemetry
{
    public static readonly ActivitySource Source = new("Orchestration");
}

/// <summary>Outermost behaviour: a span per use case, tagged with its outcome.</summary>
public sealed class TelemetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var activity = Telemetry.Source.StartActivity(typeof(TRequest).Name);
        var response = await next();
        if (response.IsFailure)
        {
            activity?.SetTag("error.code", response.Error.Code);
            activity?.SetTag("error.type", response.Error.Type.ToString());
        }

        return response;
    }
}

/// <summary>
/// Logs expected failures (error code and type) and how long the use case took. Successes are left to the
/// telemetry span, and exceptions to the global handler, so each outcome is logged once.
/// </summary>
public sealed partial class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger, ICorrelationContext correlation)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await next();
        if (response.IsFailure)
        {
            using var scope = logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = correlation.CorrelationId });
            LogFailure(logger, typeof(TRequest).Name, response.Error.Code, response.Error.Type,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }

        return response;
    }

    [LoggerMessage(EventId = 4000, Level = LogLevel.Warning,
        Message = "{Request} failed with {ErrorCode} ({ErrorType}) after {ElapsedMs:0.0} ms")]
    private static partial void LogFailure(ILogger logger, string request, string errorCode, ErrorType errorType, double elapsedMs);
}

/// <summary>Business-stage validation before any transaction opens.</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var failures = validators.SelectMany(v => v.Validate(request)).ToList();
        if (failures.Count == 0)
        {
            return next();
        }

        var error = Error.Validation("orchestration.invalid_request",
            string.Join("; ", failures.Select(f => $"{f.Field}: {f.Message}")));
        return Task.FromResult(Fail(error));
    }

    internal static TResponse Fail(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)Result.Failure(error);
        }

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var failure = typeof(Result).GetMethod(nameof(Result.Failure), 1, [typeof(Error)])!.MakeGenericMethod(valueType);
        return (TResponse)failure.Invoke(null, [error])!;
    }
}

/// <summary>Innermost behaviour for commands: commit on success, roll back on failure. Queries pass through.</summary>
public sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IBaseCommand)
        {
            return await next();
        }

        var response = await next();
        if (response.IsSuccess)
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        else
        {
            await unitOfWork.RollbackAsync(cancellationToken);
        }

        return response;
    }
}
