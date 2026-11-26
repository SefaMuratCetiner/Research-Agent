namespace ResearchAgent.Application.Abstractions.Correlation;

/// <summary>The correlation id of the work in progress: the HTTP request's or the consumed message's.</summary>
public interface ICorrelationContext
{
    Guid? CorrelationId { get; }
}
