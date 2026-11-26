using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions;

/// <summary>A use-case request. Handlers return a Result so expected failures stay explicit.</summary>
public interface IRequest<TResponse>
    where TResponse : Result;

/// <summary>Requests that change state and need the unit of work committed when they succeed.</summary>
public interface ITransactionalRequest;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>Wraps every handler. Registered order is outer to inner.</summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}

public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        where TResponse : Result;
}

/// <summary>Business-stage validation. Returns failures grouped by field.</summary>
public interface IValidator<in TRequest>
{
    IReadOnlyList<ValidationFailure> Validate(TRequest request);
}

public sealed record ValidationFailure(string Field, string Message);
