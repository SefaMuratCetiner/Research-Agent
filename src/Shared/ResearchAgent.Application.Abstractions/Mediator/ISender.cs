using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        where TResponse : Result;
}
