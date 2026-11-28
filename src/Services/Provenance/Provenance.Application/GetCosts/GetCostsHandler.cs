using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Provenance.Application.GetCosts;

public sealed class GetCostsHandler(ILedger ledger, IClock clock) : IQueryHandler<GetCostsQuery, IReadOnlyList<CostLine>>
{
    public async Task<Result<IReadOnlyList<CostLine>>> Handle(GetCostsQuery request, CancellationToken cancellationToken)
    {
        var end = request.To ?? clock.UtcNow;
        var start = request.From ?? end.AddDays(-30);
        return start >= end
            ? ProvenanceErrors.InvalidPeriod
            : Result.Success(await ledger.CostsBetweenAsync(start, end, cancellationToken));
    }
}
