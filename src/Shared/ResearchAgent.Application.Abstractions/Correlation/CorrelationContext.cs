namespace ResearchAgent.Application.Abstractions.Correlation;

/// <summary>Scoped holder. The edge that starts the scope (HTTP middleware, message consumer) sets it once.</summary>
public sealed class CorrelationContext : ICorrelationContext
{
    public Guid? CorrelationId { get; private set; }

    public void Set(Guid? correlationId)
    {
        if (CorrelationId is not null && correlationId != CorrelationId)
        {
            throw new InvalidOperationException("The correlation id is already set for this scope.");
        }

        CorrelationId = correlationId;
    }
}
