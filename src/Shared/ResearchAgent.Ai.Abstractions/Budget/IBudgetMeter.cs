using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>
/// The spending cap of the current step. Every priced call reserves its worst-case cost first, then commits the
/// actual cost. A reservation that would pass the cap is refused. The meter may be shared by several processes (one
/// step's attempts), so every operation is asynchronous.
/// </summary>
public interface IBudgetMeter
{
    /// <summary>Reserves <paramref name="amount"/>, or fails with <c>ai.budget_exceeded</c> (or a meter-specific stop).</summary>
    Task<Result> TryReserveAsync(Money amount, CancellationToken cancellationToken);

    /// <summary>Turns a reservation into the actual cost. Runs even when the caller was cancelled.</summary>
    Task CommitAsync(Money reserved, Money actual, CancellationToken cancellationToken);

    /// <summary>Gives back a reservation that was not spent.</summary>
    Task ReleaseAsync(Money reserved, CancellationToken cancellationToken);

    /// <summary>What can still be reserved.</summary>
    Task<Money> RemainingAsync(CancellationToken cancellationToken);
}
