using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Fakes;

internal sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; } = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
}
