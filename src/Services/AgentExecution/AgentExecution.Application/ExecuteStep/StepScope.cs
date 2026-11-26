using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>
/// The budget of the step being executed, one per message scope. The executor opens it with the cap the orchestrator
/// reserved; every priced call below reserves against it.
/// </summary>
public sealed class StepScope : IBudgetMeter
{
    private StepBudgetMeter? _meter;

    public void Open(Money cap)
    {
        if (_meter is not null)
        {
            throw new InvalidOperationException("The step scope is already open.");
        }

        _meter = new StepBudgetMeter(cap);
    }

    private StepBudgetMeter Meter => _meter ?? throw new InvalidOperationException("No step is open in this scope.");

    public Money Cap => Meter.Cap;
    public Money Spent => Meter.Spent;
    public Money Reserved => Meter.Reserved;
    public Money Remaining => Meter.Remaining;
    public Result TryReserve(Money amount) => Meter.TryReserve(amount);
    public void Commit(Money reserved, Money actual) => Meter.Commit(reserved, actual);
    public void Release(Money reserved) => Meter.Release(reserved);
}
