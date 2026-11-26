using Knowledge.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.ListReports;

/// <summary>The newest archived reports, at most 200.</summary>
public sealed class ListReportsHandler(IKnowledgeStore store) : IQueryHandler<ListReportsQuery, IReadOnlyList<ReportSummary>>
{
    public async Task<Result<IReadOnlyList<ReportSummary>>> Handle(ListReportsQuery request, CancellationToken cancellationToken) =>
        Result.Success(await store.ListReportsAsync(Math.Clamp(request.Limit, 1, 200), cancellationToken));
}
