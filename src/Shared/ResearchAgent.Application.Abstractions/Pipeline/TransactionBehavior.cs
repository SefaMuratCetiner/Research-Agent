using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>Innermost behaviour for commands: commit on success, roll back on failure. Queries pass through.</summary>
public sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> nextStep, CancellationToken cancellationToken)
    {
        if (request is not IBaseCommand)
        {
            return await nextStep();
        }

        var response = await nextStep();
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
