using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace Provenance.Application;

public sealed record LedgerEntry(long Sequence, Guid MessageId, Guid? RunId, string Type, string PayloadJson, DateTimeOffset RecordedAt);

public sealed record CostLine(string Purpose, string Provider, string Model, long Calls, long CacheHits, long InputTokens, long OutputTokens,
    long Searches, decimal CostUsd);

public sealed record RunCosts(Guid RunId, decimal TotalUsd, IReadOnlyList<CostLine> Lines);

/// <summary>The ledger never changes a recorded entry; the store enforces it too.</summary>
public interface ILedger
{
    /// <summary>Appends inside the current unit of work. A message already recorded is ignored.</summary>
    Task AppendAsync(Guid messageId, Guid? runId, IIntegrationMessage message, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<LedgerEntry>> TimelineAsync(Guid runId, CancellationToken cancellationToken);
    Task<RunCosts> CostsAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CostLine>> CostsBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
}

/// <summary>Records any integration message it is registered for, keyed by the message id.</summary>
public sealed class LedgerRecorder<TMessage>(ILedger ledger, IClock clock) : IMessageHandler<TMessage>
    where TMessage : IIntegrationMessage
{
    public async Task<Result> HandleAsync(TMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        await ledger.AppendAsync(context.MessageId, RunIdOf(message) ?? context.CorrelationId, message, clock.UtcNow, cancellationToken);
        return Result.Success();
    }

    internal static Guid? RunIdOf(IIntegrationMessage message) => message switch
    {
        ResearchRunStartedV1 m => m.RunId,
        ResearchRunCompletedV1 m => m.RunId,
        SourcesCapturedV1 m => m.RunId,
        TokenUsageRecordedV1 m => m.RunId,
        AgentStepCompletedV1 m => m.RunId,
        AgentStepFailedV1 m => m.RunId,
        _ => null,
    };
}
