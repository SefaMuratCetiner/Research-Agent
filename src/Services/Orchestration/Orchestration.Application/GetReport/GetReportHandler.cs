using Orchestration.Application.Common;
using Orchestration.Domain.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.GetReport;

public sealed class GetReportHandler(IRunQueries queries) : IQueryHandler<GetReportQuery, RunReportView>
{
    public async Task<Result<RunReportView>> Handle(GetReportQuery request, CancellationToken cancellationToken)
    {
        var status = await queries.GetStatusAsync(request.RunId, cancellationToken);
        if (status is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        return await queries.GetReportAsync(request.RunId, cancellationToken) is { } report
            ? report
            : OrchestrationErrors.ReportNotReady;
    }
}
