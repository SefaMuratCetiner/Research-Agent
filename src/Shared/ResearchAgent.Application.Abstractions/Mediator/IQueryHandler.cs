using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
