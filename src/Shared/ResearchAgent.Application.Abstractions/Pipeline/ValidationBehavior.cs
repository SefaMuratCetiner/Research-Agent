using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>Business-stage validation before any transaction opens.</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators, UseCaseOptions options)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> nextStep, CancellationToken cancellationToken)
    {
        var failures = validators.SelectMany(v => v.Validate(request)).ToList();
        if (failures.Count == 0)
        {
            return nextStep();
        }

        var error = options.InvalidRequest with { Message = string.Join("; ", failures.Select(f => $"{f.Field}: {f.Message}")) };
        return Task.FromResult(ResultFactory.Failure<TResponse>(error));
    }
}
