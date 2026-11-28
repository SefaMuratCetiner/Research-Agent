namespace ResearchAgent.Application.Abstractions.MessageHandling;

/// <summary>Metadata of the message being handled.</summary>
/// <param name="MessageId">The outbox id the producer gave the message; the inbox key.</param>
/// <param name="MessageType">The contract type name, which is also the routing key.</param>
/// <param name="DeliveryAttempt">1 for the first delivery, plus one per retry.</param>
/// <param name="CorrelationId">The business correlation id the message travelled with.</param>
/// <param name="Actor">Who caused the message, when the producer knew; <c>null</c> for system work.</param>
/// <param name="TraceId">The W3C trace id of the consumer span, when traced.</param>
/// <param name="LastDelivery">No retry follows this delivery: a failure now goes to the dead-letter queue.</param>
public sealed record MessageContext(
    Guid MessageId, string MessageType, int DeliveryAttempt, Guid? CorrelationId, string? Actor = null, string? TraceId = null, bool LastDelivery = false);
