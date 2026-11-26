using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Pipeline;

/// <summary>Outermost behaviour: a span per use case, tagged with its outcome.</summary>
public sealed class TelemetryBehavior<TRequest, TResponse>(UseCaseOptions options) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var activity = options.ActivitySource.StartActivity(typeof(TRequest).Name);
        var response = await next();
        if (response.IsFailure)
        {
            activity?.SetTag("error.code", response.Error.Code);
            activity?.SetTag("error.type", response.Error.Type.ToString());
        }

        return response;
    }
}
