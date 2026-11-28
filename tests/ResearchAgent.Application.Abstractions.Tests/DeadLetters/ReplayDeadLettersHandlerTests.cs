using ResearchAgent.Application.Abstractions.DeadLetters;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.Contracts.Operations;

namespace ResearchAgent.Application.Abstractions.Tests.DeadLetters;

public sealed class ReplayDeadLettersHandlerTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Replays_the_dead_letters_and_queues_an_audit_message_with_the_caller()
    {
        var deadLetters = new FakeDeadLetters(parked: 3);
        var outbox = new RecordingOutbox();
        var handler = new ReplayDeadLettersHandler(deadLetters, outbox, new FixedCaller("sefa@ops"), new FixedClock(_now));

        var result = await handler.Handle(new ReplayDeadLettersCommand(null), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DeadLetterReplayResult("sample", 3), result.Value);
        var audit = Assert.IsType<DeadLettersReplayedV1>(Assert.Single(outbox.Messages));
        Assert.Equal(new DeadLettersReplayedV1("sample", 3, "sefa@ops", _now), audit);
    }

    [Theory]
    [InlineData(null, 100)]
    [InlineData(0, 1)]
    [InlineData(5000, 1000)]
    [InlineData(25, 25)]
    public async Task Caps_the_batch_size(int? requested, int expected)
    {
        var deadLetters = new FakeDeadLetters(parked: 0);
        var handler = new ReplayDeadLettersHandler(deadLetters, new RecordingOutbox(), new FixedCaller("ops"), new FixedClock(_now));

        await handler.Handle(new ReplayDeadLettersCommand(requested), TestContext.Current.CancellationToken);

        Assert.Equal(expected, deadLetters.LastMax);
    }
}
