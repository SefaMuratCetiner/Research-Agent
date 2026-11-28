using ResearchAgent.Contracts.Common;

namespace Provenance.Application.Common;

/// <summary>The ledger never changes a recorded entry; the store enforces it too.</summary>
public interface ILedger
{
    /// <summary>Appends inside the current unit of work. A message already recorded is ignored.</summary>
    Task AppendAsync(Guid messageId, Guid? runId, IIntegrationMessage message, LedgerAudit audit, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<LedgerEntry>> TimelineAsync(Guid runId, CancellationToken cancellationToken);
    Task<RunCosts> CostsAsync(Guid runId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CostLine>> CostsBetweenAsync(DateTimeOffset since, DateTimeOffset until, CancellationToken cancellationToken);
}
