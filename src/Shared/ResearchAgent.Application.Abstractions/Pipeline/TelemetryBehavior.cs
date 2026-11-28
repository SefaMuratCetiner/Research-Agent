using System.Diagnostics;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>
/// Outermost behaviour: a span per use case. An expected failure is tagged with its error code (it is not a span
/// error); an exception marks the span as failed and records it, then goes on to the entry boundary.
/// </summary>
public sealed class TelemetryBehavior<TRequest, TResponse>(UseCaseOptions options) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> nextStep, CancellationToken cancellationToken)
    {
        using var activity = options.ActivitySource.StartActivity(typeof(TRequest).Name);
        try
        {
            var response = await nextStep();
            if (response.IsFailure)
            {
                activity?.SetTag("error.code", response.Error.Code);
                activity?.SetTag("error.type", response.Error.Type.ToString());
            }

            return response;
        }
        catch (Exception exception) when (activity is not null)
        {
            activity.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            activity.AddException(exception);
            throw;
        }
    }
}
