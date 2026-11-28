using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow => now;
}
