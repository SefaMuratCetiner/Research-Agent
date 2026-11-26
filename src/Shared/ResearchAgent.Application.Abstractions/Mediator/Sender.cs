using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>
/// A small in-house mediator: resolves the handler and wraps it in the registered behaviours,
/// and publishes domain events to their handlers.
/// </summary>
public sealed class Sender(IServiceProvider services) : ISender, IPublisher
{
    public async Task PublishDomainEventAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var wrapperType = typeof(EventDispatcher<>).MakeGenericType(domainEvent.GetType());
        var dispatcher = (IEventDispatcher)Activator.CreateInstance(wrapperType)!;
        await dispatcher.Dispatch(domainEvent, services, cancellationToken);
    }

    private interface IEventDispatcher
    {
        Task Dispatch(IDomainEvent domainEvent, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class EventDispatcher<TEvent> : IEventDispatcher
        where TEvent : IDomainEvent
    {
        public async Task Dispatch(IDomainEvent domainEvent, IServiceProvider services, CancellationToken cancellationToken)
        {
            var handlers = (IEnumerable<IDomainEventHandler<TEvent>>?)services.GetService(
                typeof(IEnumerable<IDomainEventHandler<TEvent>>)) ?? [];
            foreach (var handler in handlers)
            {
                await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
            }
        }
    }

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
