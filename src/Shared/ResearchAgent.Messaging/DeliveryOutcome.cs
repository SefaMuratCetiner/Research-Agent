namespace ResearchAgent.Messaging;

/// <summary>What the consumer does with a delivery after the handler ran.</summary>
public enum DeliveryOutcome
{
    Acknowledge,
    Retry,
    DeadLetter,
}
