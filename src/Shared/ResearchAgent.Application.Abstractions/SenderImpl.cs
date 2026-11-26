using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions;

/// <summary>A small in-house mediator: resolves the handler and wraps it in the registered behaviours.</summary>
public sealed class Sender(IServiceProvider services) : ISender
{
    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        where TResponse : Result
    {
        ArgumentNullException.ThrowIfNull(request);
        var wrapperType = typeof(RequestDispatcher<,>).MakeGenericType(request.GetType(), typeof(TResponse));
        var dispatcher = (IRequestDispatcher<TResponse>)Activator.CreateInstance(wrapperType)!;
        return dispatcher.Dispatch(request, services, cancellationToken);
    }

    private interface IRequestDispatcher<TResponse>
        where TResponse : Result
    {
        Task<TResponse> Dispatch(object request, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class RequestDispatcher<TRequest, TResponse> : IRequestDispatcher<TResponse>
        where TRequest : IRequest<TResponse>
        where TResponse : Result
    {
        public Task<TResponse> Dispatch(object request, IServiceProvider services, CancellationToken cancellationToken)
        {
            var typed = (TRequest)request;
            var handler = (IRequestHandler<TRequest, TResponse>?)services.GetService(typeof(IRequestHandler<TRequest, TResponse>))
                ?? throw new InvalidOperationException($"No handler registered for {typeof(TRequest).Name}.");
            var behaviors = ((IEnumerable<IPipelineBehavior<TRequest, TResponse>>?)services.GetService(
                typeof(IEnumerable<IPipelineBehavior<TRequest, TResponse>>)) ?? []).ToArray();

            RequestHandlerDelegate<TResponse> next = () => handler.Handle(typed, cancellationToken);
            for (var i = behaviors.Length - 1; i >= 0; i--)
            {
                var behavior = behaviors[i];
                var inner = next;
                next = () => behavior.Handle(typed, inner, cancellationToken);
            }

            return next();
        }
    }
}
