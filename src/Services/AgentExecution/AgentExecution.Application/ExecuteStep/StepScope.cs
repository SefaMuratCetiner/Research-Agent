using AgentExecution.Application.Shared;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.Shared;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>
/// The budget of the step being executed, one per message scope, backed by the step's shared ledger row. Every
/// priced call below reserves against it; a step that another attempt finished, or whose run ended, is stopped.
/// </summary>
public sealed class StepScope(IStepBudgetLedger ledger) : IBudgetMeter
{
    private Guid? _stepId;

    public async Task<StepBudgetState> OpenAsync(StepInfo step, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_stepId is not null)
        {
            throw new InvalidOperationException("The step scope is already open.");
        }

        var state = await ledger.OpenAsync(step.RunId, step.StepId, step.Cap, now, cancellationToken);
        _stepId = step.StepId;
        return state;
    }

    /// <summary>Closes the step in the current unit of work; see <see cref="IStepBudgetLedger.CloseAsync"/>.</summary>
    public Task<Money?> CloseAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        ledger.CloseAsync(StepId, now, cancellationToken);

    private Guid StepId => _stepId ?? throw new InvalidOperationException("No step is open in this scope.");

    public async Task<Result> TryReserveAsync(Money amount, CancellationToken cancellationToken) =>
        await ledger.TryReserveAsync(StepId, amount, cancellationToken) switch
        {
            ReserveOutcome.Reserved => Result.Success(),
            ReserveOutcome.OverCap => AiErrors.BudgetExceeded,
            _ => AgentErrors.StepStopped,
        };

    public Task CommitAsync(Money reserved, Money actual, CancellationToken cancellationToken) =>
        ledger.CommitAsync(StepId, reserved, actual, cancellationToken);

    public Task ReleaseAsync(Money reserved, CancellationToken cancellationToken) =>
        ledger.ReleaseAsync(StepId, reserved, cancellationToken);

    public Task<Money> RemainingAsync(CancellationToken cancellationToken) =>
        ledger.RemainingAsync(StepId, cancellationToken);
}
