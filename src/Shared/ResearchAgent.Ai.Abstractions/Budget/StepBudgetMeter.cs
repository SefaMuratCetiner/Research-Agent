using ResearchAgent.Ai.Abstractions.Shared;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>Thread-safe meter for one step. Parallel calls inside the step share it.</summary>
public sealed class StepBudgetMeter(Money cap) : IBudgetMeter
{
    private readonly Lock _gate = new();
    private Money _spent = Money.Zero;
    private Money _reserved = Money.Zero;

    public Money Cap { get; } = cap;

    public Money Spent { get { lock (_gate) { return _spent; } } }

    public Money Reserved { get { lock (_gate) { return _reserved; } } }

    public Money Remaining { get { lock (_gate) { return Cap - _spent - _reserved; } } }

    public Result TryReserve(Money amount)
    {
        lock (_gate)
        {
            if (_spent + _reserved + amount > Cap)
            {
                return AiErrors.BudgetExceeded;
            }

            _reserved += amount;
            return Result.Success();
        }
    }

    public void Commit(Money reserved, Money actual)
    {
        lock (_gate)
        {
            _reserved -= reserved;
            _spent += actual;
        }
    }

    public void Release(Money reserved)
    {
        lock (_gate)
        {
            _reserved -= reserved;
        }
    }
}
