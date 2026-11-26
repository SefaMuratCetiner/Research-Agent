namespace ResearchAgent.Application.Abstractions;

/// <summary>The correlation id of the work in progress: the HTTP request's or the consumed message's.</summary>
public interface ICorrelationContext
{
    Guid? CorrelationId { get; }
}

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
