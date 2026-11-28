using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Operations;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.DeadLetters;

/// <summary>
/// Replays dead letters and records who did it: a <see cref="DeadLettersReplayedV1"/> goes out through the outbox
/// for Provenance to audit, committed by the transaction behaviour.
/// </summary>
public sealed class ReplayDeadLettersHandler(IDeadLetters deadLetters, IOutbox outbox, ICurrentCaller caller, IClock clock)
    : ICommandHandler<ReplayDeadLettersCommand, DeadLetterReplayResult>
{
    internal const int DefaultMaxMessages = 100;
    internal const int MaxMessagesLimit = 1000;

    public async Task<Result<DeadLetterReplayResult>> Handle(ReplayDeadLettersCommand request, CancellationToken cancellationToken)
    {
        var replayed = await deadLetters.ReplayAsync(Math.Clamp(request.MaxMessages ?? DefaultMaxMessages, 1, MaxMessagesLimit), cancellationToken);
        outbox.Enqueue(new DeadLettersReplayedV1(deadLetters.Service, replayed, caller.CallerId, clock.UtcNow));
        return Result.Success(new DeadLetterReplayResult(deadLetters.Service, replayed));
    }
}
