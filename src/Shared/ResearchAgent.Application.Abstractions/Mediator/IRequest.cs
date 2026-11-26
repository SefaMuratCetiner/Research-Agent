using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>A use-case request. Handlers return a Result so expected failures stay explicit.</summary>
public interface IRequest<TResponse>
    where TResponse : Result;
