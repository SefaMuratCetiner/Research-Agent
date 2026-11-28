using Knowledge.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.GetArchivedReport;

public sealed class GetArchivedReportHandler(IKnowledgeStore store) : IQueryHandler<GetArchivedReportQuery, ArchivedReport>
{
    public async Task<Result<ArchivedReport>> Handle(GetArchivedReportQuery request, CancellationToken cancellationToken) =>
        await store.GetReportAsync(request.RunId, cancellationToken) is { } report ? report : KnowledgeErrors.ReportNotFound;
}
