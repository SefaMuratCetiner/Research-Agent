using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>A read. Never commits, so a query handler must not change state.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
