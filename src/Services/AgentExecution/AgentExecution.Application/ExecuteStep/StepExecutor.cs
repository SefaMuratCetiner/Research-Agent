using AgentExecution.Application.Common;
using AgentExecution.Application.Roles;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Common;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Contracts.Usage;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>
/// Runs one step: opens its shared budget, runs the role, and closes the budget and queues the result and the usage
/// records in the same transaction as the inbox row, so exactly one attempt reports the step. Expected failures are reported to the orchestrator; outages are retried through the
/// message retry queues and reported as failed on the last delivery.
/// </summary>
public sealed class StepExecutor(StepScope scope, UsageCollector usage, IOutbox outbox, IClock clock)
{
    public const string ServiceName = "agent-execution";

    /// <summary>Failures worth another delivery: a dependency was down. Everything else would fail the same way again.</summary>
    internal static readonly HashSet<string> Transient =
    [
        AgentErrors.SourcesUnavailable.Code,
        AgentErrors.KnowledgeUnavailable.Code,
        AiErrors.EmptyResponse.Code,
    ];

    public async Task<Result> ExecuteAsync(IIntegrationMessage command, IAgentRole role, bool lastDelivery, CancellationToken cancellationToken)
    {
        var step = StepInfo.Of(command);
        if (await scope.OpenAsync(step, clock.UtcNow, cancellationToken) != StepBudgetState.Open)
        {
            // Another attempt already reported this step, or the run ended: there is nothing left to do or to report.
            return Result.Success();
        }

        var result = await role.ExecuteAsync(command, cancellationToken);
        if (result.IsFailure && Transient.Contains(result.Error.Code) && !lastDelivery)
        {
            // The step stays open: the next delivery continues with what is left of the same budget.
            return result.Error.Type == ErrorType.Unexpected ? result.Error : AppError.Unexpected(result.Error.Code, result.Error.Message);
        }

        var records = usage.Records;
        var now = clock.UtcNow;
        foreach (var record in records)
        {
            outbox.Enqueue(new TokenUsageRecordedV1(step.RunId, step.StepId, ServiceName, record.Purpose, record.Provider, record.Model,
                record.InputTokens, record.OutputTokens, record.Searches, record.Cost.Usd, record.CacheHit, now), step.RunId);
        }

        // Stopped mid-way, or another attempt reported first: the spend above is recorded, the result is not.
        var charge = result.IsFailure && result.Error.Code == AgentErrors.StepStopped.Code
            ? null
            : await scope.CloseAsync(now, cancellationToken);
        if (charge is not { } cost)
        {
            return Result.Success();
        }

        // The orchestrator charges what the step may have cost across every attempt, not only this one.
        var total = new UsageV1(
            cost.Usd,
            records.Sum(r => r.InputTokens),
            records.Sum(r => r.OutputTokens),
            records.Sum(r => r.Searches));

        outbox.Enqueue(result.IsSuccess
            ? new AgentStepCompletedV1(step.RunId, step.StepId, step.Attempt, step.Role, result.Value, total)
            : new AgentStepFailedV1(step.RunId, step.StepId, step.Attempt, step.Role, result.Error.Code, result.Error.Message, total),
            step.RunId);
        return Result.Success();
    }
}
