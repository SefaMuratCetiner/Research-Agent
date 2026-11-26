using ResearchAgent.Contracts.Shared;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.MessageHandling;

/// <summary>
/// Handles one integration message type. Return a failure for expected outcomes: the consumer acknowledges
/// NotFound and Conflict, dead-letters Validation, and retries Unexpected. Throw only for defects and outages.
/// </summary>
public interface IMessageHandler<in TMessage>
    where TMessage : IIntegrationMessage
{
    Task<Result> HandleAsync(TMessage message, MessageContext context, CancellationToken cancellationToken);
}
