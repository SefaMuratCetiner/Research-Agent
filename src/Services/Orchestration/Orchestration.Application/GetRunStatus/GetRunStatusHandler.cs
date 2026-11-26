using Orchestration.Application.Shared;
using Orchestration.Domain.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.GetRunStatus;

public sealed class GetRunStatusHandler(IRunQueries queries) : IQueryHandler<GetRunStatusQuery, RunStatusView>
{
    public async Task<Result<RunStatusView>> Handle(GetRunStatusQuery request, CancellationToken cancellationToken) =>
        await queries.GetStatusAsync(request.RunId, cancellationToken) is { } view
            ? view
            : OrchestrationErrors.RunNotFound;
}
