using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions;

/// <summary>Metadata of the message being handled.</summary>
public sealed record MessageContext(Guid MessageId, string MessageType, int DeliveryAttempt, Guid? CorrelationId);

/// <summary>
/// Handles one integration message type. Return a failure for expected outcomes: the consumer acknowledges
/// NotFound and Conflict, dead-letters Validation, and retries Unexpected. Throw only for defects and outages.
/// </summary>
public interface IMessageHandler<in TMessage>
    where TMessage : IIntegrationMessage
{
    Task<Result> HandleAsync(TMessage message, MessageContext context, CancellationToken cancellationToken);
}
