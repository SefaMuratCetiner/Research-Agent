using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>Thread-safe, in-process meter for one step. Parallel calls inside the step share it.</summary>
public sealed class StepBudgetMeter(Money cap) : IBudgetMeter
{
    private readonly Lock _gate = new();
    private Money _spent = Money.Zero;
    private Money _reserved = Money.Zero;

    public Money Cap { get; } = cap;

    public Money Spent { get { lock (_gate) { return _spent; } } }

    public Money Reserved { get { lock (_gate) { return _reserved; } } }

    public Money Remaining { get { lock (_gate) { return Cap - _spent - _reserved; } } }

    public Task<Result> TryReserveAsync(Money amount, CancellationToken cancellationToken) => Task.FromResult(TryReserve(amount));

    public Task CommitAsync(Money reserved, Money actual, CancellationToken cancellationToken)
    {
        Commit(reserved, actual);
        return Task.CompletedTask;
    }

    public Task ReleaseAsync(Money reserved, CancellationToken cancellationToken)
    {
        Release(reserved);
        return Task.CompletedTask;
    }

    public Task<Money> RemainingAsync(CancellationToken cancellationToken) => Task.FromResult(Remaining);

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
