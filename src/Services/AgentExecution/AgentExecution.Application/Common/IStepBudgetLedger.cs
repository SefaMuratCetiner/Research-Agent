using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Common;

/// <summary>
/// The budget of one step, shared by every attempt and redelivery of it, so two attempts running at once can never
/// spend past the cap together. Reservations are visible to other attempts at once; closing the step happens in the
/// caller's unit of work, together with the result it reports.
/// </summary>
public interface IStepBudgetLedger
{
    /// <summary>Opens the step with its cap, or joins it if another attempt opened it first.</summary>
    Task<StepBudgetState> OpenAsync(Guid runId, Guid stepId, Money cap, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Reserves atomically while the step is open, its run has not finished and the cap allows it.</summary>
    Task<ReserveOutcome> TryReserveAsync(Guid stepId, Money amount, CancellationToken cancellationToken);

    Task CommitAsync(Guid stepId, Money reserved, Money actual, CancellationToken cancellationToken);

    Task ReleaseAsync(Guid stepId, Money reserved, CancellationToken cancellationToken);

    Task<Money> RemainingAsync(Guid stepId, CancellationToken cancellationToken);

    /// <summary>
    /// Closes the step inside the current unit of work and returns what it may have cost across all attempts: what was
    /// spent plus what other attempts still hold. <c>null</c> when another attempt closed it first.
    /// </summary>
    Task<Money?> CloseAsync(Guid stepId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Records, inside the current unit of work, that a run ended; its open steps stop before their next priced call.</summary>
    Task MarkRunFinishedAsync(Guid runId, DateTimeOffset finishedAt, CancellationToken cancellationToken);
}
