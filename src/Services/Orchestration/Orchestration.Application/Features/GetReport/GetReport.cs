using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.GetReport;

public sealed record GetReportQuery(Guid RunId) : IRequest<Result<RunReportView>>;

public sealed class GetReportHandler(IRunQueries queries) : IRequestHandler<GetReportQuery, Result<RunReportView>>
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
