using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions;

/// <summary>A use-case request. Handlers return a Result so expected failures stay explicit.</summary>
public interface IRequest<TResponse>
    where TResponse : Result;

/// <summary>Marks a request that changes state. The transaction behaviour commits the unit of work when it succeeds.</summary>
public interface IBaseCommand;

/// <summary>A state change with no payload on success.</summary>
public interface ICommand : IRequest<Result>, IBaseCommand;

/// <summary>A state change that returns a value on success.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>, IBaseCommand;

/// <summary>A read. Never commits, so a query handler must not change state.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;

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
