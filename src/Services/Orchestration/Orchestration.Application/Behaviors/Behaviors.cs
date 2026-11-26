using System.Diagnostics;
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

/// <summary>Innermost behaviour for state-changing requests: commit on success, roll back on failure.</summary>
public sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ITransactionalRequest)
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
