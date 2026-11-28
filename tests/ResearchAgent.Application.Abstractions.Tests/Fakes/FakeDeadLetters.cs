using ResearchAgent.Application.Abstractions.DeadLetters;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

/// <summary>A dead-letter queue holding <c>Parked</c> messages; replay moves as many as asked.</summary>
public sealed class FakeDeadLetters(int parked) : IDeadLetters
{
    public int Parked { get; private set; } = parked;
    public int? LastMax { get; private set; }
    public string Service => "sample";

    public Task<int> ReplayAsync(int maxMessages, CancellationToken cancellationToken)
    {
        LastMax = maxMessages;
        var moved = Math.Min(Parked, maxMessages);
        Parked -= moved;
        return Task.FromResult(moved);
    }
}
