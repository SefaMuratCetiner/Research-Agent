using ResearchAgent.SharedKernel;

namespace ResearchAgent.Messaging;

public static class DeliveryPolicy
{
    /// <summary>Maps an expected failure to acknowledge, retry or dead-letter.</summary>
    public static DeliveryOutcome For(Result result) => result.IsSuccess
        ? DeliveryOutcome.Acknowledge
        : result.Error.Type switch
        {
            ErrorType.NotFound or ErrorType.Conflict or ErrorType.Forbidden => DeliveryOutcome.Acknowledge,
            ErrorType.Validation => DeliveryOutcome.DeadLetter,
            _ => DeliveryOutcome.Retry,
        };
}
