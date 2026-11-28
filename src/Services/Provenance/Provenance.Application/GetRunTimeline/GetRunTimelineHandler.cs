using Provenance.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Provenance.Application.GetRunTimeline;

/// <summary>Every recorded message of a run, in the order it was recorded.</summary>
public sealed class GetRunTimelineHandler(ILedger ledger) : IQueryHandler<GetRunTimelineQuery, IReadOnlyList<LedgerEntry>>
{
    public async Task<Result<IReadOnlyList<LedgerEntry>>> Handle(GetRunTimelineQuery request, CancellationToken cancellationToken) =>
        Result.Success(await ledger.TimelineAsync(request.RunId, cancellationToken));
}
