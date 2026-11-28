using System.Diagnostics;
using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>
/// Reports expected failures (error code and type) and how long the use case took. Successes are left to the
/// telemetry span, and exceptions to the entry boundary, so each outcome is recorded once.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(IUseCaseLog log, ICorrelationContext correlation)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> nextStep, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await nextStep();
        if (response.IsFailure)
        {
            log.Failed(typeof(TRequest).Name, response.Error, Stopwatch.GetElapsedTime(started), correlation.CorrelationId);
        }

        return response;
    }
}
