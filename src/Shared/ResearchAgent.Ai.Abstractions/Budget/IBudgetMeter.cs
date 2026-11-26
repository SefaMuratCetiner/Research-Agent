using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>
/// The spending cap of the current step. Every priced call reserves its worst-case cost first, then commits the
/// actual cost. A reservation that would pass the cap is refused.
/// </summary>
public interface IBudgetMeter
{
    Money Cap { get; }
    Money Spent { get; }
    Money Reserved { get; }
    Money Remaining { get; }
    Result TryReserve(Money amount);
    void Commit(Money reserved, Money actual);
    void Release(Money reserved);
}
