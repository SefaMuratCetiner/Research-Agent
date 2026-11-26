namespace ResearchAgent.Application.Abstractions.MessageHandling;

/// <summary>Metadata of the message being handled.</summary>
public sealed record MessageContext(Guid MessageId, string MessageType, int DeliveryAttempt, Guid? CorrelationId);
