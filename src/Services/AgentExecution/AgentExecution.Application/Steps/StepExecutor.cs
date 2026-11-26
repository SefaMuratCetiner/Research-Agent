using AgentExecution.Application.Roles;
using ResearchAgent.Ai;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Steps;

/// <summary>Who and what a step command is about, read the same way for every role.</summary>
public sealed record StepInfo(Guid RunId, Guid StepId, int Attempt, string Role, Money Cap)
{
    public static StepInfo Of(IIntegrationMessage command) => command switch
    {
        ExecutePlannerV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Planner, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteSubResearcherV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.SubResearcher, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteVerifierV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Verifier, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteSynthesizerV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.Synthesizer, Money.FromUsd(c.BudgetCapUsd)),
        ExecuteReportCheckV1 c => new(c.RunId, c.StepId, c.Attempt, AgentRoles.ReportChecker, Money.FromUsd(c.BudgetCapUsd)),
        _ => throw new ArgumentException($"{command.GetType().Name} is not a step command.", nameof(command)),
    };
}

/// <summary>
/// Runs one step: opens its budget, runs the role, and queues the result and the usage records in the same
/// transaction as the inbox row. Expected failures are reported to the orchestrator; outages are retried through the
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

    public async Task<Result> ExecuteAsync<TCommand>(TCommand command, IAgentRole<TCommand> role, bool lastDelivery, CancellationToken cancellationToken)
        where TCommand : IIntegrationMessage
    {
        var step = StepInfo.Of(command);
        scope.Open(step.Cap);

        var result = await role.ExecuteAsync(command, cancellationToken);
        if (result.IsFailure && Transient.Contains(result.Error.Code) && !lastDelivery)
        {
            return result.Error.Type == ErrorType.Unexpected ? result.Error : Error.Unexpected(result.Error.Code, result.Error.Message);
        }

        var records = usage.Records;
        var total = new UsageV1(
            records.Aggregate(Money.Zero, (sum, r) => sum + r.Cost).Usd,
            records.Sum(r => r.InputTokens),
            records.Sum(r => r.OutputTokens),
            records.Sum(r => r.Searches));

        var now = clock.UtcNow;
        foreach (var record in records)
        {
            outbox.Enqueue(new TokenUsageRecordedV1(step.RunId, step.StepId, ServiceName, record.Purpose, record.Provider, record.Model,
                record.InputTokens, record.OutputTokens, record.Searches, record.Cost.Usd, record.CacheHit, now), step.RunId);
        }

        outbox.Enqueue(result.IsSuccess
            ? new AgentStepCompletedV1(step.RunId, step.StepId, step.Attempt, step.Role, result.Value, total)
            : new AgentStepFailedV1(step.RunId, step.StepId, step.Attempt, step.Role, result.Error.Code, result.Error.Message, total),
            step.RunId);
        return Result.Success();
    }
}
