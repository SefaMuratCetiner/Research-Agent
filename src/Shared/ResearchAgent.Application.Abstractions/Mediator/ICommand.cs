using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>A state change with no payload on success.</summary>
public interface ICommand : IRequest<Result>, IBaseCommand;

/// <summary>A state change that returns a value on success.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>, IBaseCommand;
