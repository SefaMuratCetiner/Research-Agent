namespace ResearchAgent.SharedKernel;

/// <summary>The current time. Injected so time-dependent rules are testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
