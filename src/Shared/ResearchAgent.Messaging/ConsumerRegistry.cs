using Microsoft.Extensions.DependencyInjection;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

/// <summary>The message types this service consumes and how to dispatch each one.</summary>
public sealed class ConsumerRegistry
{
    private readonly Dictionary<string, Func<IServiceProvider, IIntegrationMessage, MessageContext, CancellationToken, Task<Result>>> _handlers =
        new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> RoutingKeys => _handlers.Keys;

    public void Register<TMessage>()
        where TMessage : IIntegrationMessage =>
        _handlers[typeof(TMessage).Name] = (sp, message, context, ct) =>
            sp.GetRequiredService<IMessageHandler<TMessage>>().HandleAsync((TMessage)message, context, ct);

    public bool TryGet(string type, out Func<IServiceProvider, IIntegrationMessage, MessageContext, CancellationToken, Task<Result>> handler) =>
        _handlers.TryGetValue(type, out handler!);
}
