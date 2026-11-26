namespace ResearchAgent.SharedKernel;

/// <summary>The current time. Injected so time-dependent rules are testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>Creates identifiers. Production uses time-ordered UUID v7.</summary>
public interface IIdGenerator
{
    Guid NewId();
}

/// <summary>Who is calling. One user today; the port leaves room for ownership checks later.</summary>
public interface ICurrentCaller
{
    string CallerId { get; }
}

public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}

public sealed class UuidV7Generator : IIdGenerator
{
    public Guid NewId() => Guid.CreateVersion7();
}
