using Provenance.Application.RecordMessage;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Common;
using ResearchAgent.SharedKernel;

namespace Provenance.EntryPoints.RecordMessage;

/// <summary>Records any integration message it is registered for.</summary>
public sealed class LedgerConsumer<TMessage>(ISender sender) : IMessageHandler<TMessage>
    where TMessage : IIntegrationMessage
{
    public Task<Result> HandleAsync(TMessage message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordMessageCommand(context.MessageId, context.CorrelationId, message, context.TraceId, context.Actor), cancellationToken);
}
