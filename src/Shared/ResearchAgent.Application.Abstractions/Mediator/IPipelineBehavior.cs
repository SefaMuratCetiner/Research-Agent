using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>Wraps every handler. Registered order is outer to inner.</summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> nextStep, CancellationToken cancellationToken);
}
