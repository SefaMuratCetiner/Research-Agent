using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Provenance.Application.GetRunCosts;

/// <summary>What a run cost, per purpose, provider and model.</summary>
public sealed class GetRunCostsHandler(ILedger ledger) : IQueryHandler<GetRunCostsQuery, RunCosts>
{
    public async Task<Result<RunCosts>> Handle(GetRunCostsQuery request, CancellationToken cancellationToken) =>
        Result.Success(await ledger.CostsAsync(request.RunId, cancellationToken));
}
