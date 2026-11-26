using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.GetRunStatus;

public sealed record GetRunStatusQuery(Guid RunId) : IRequest<Result<RunStatusView>>;

public sealed class GetRunStatusHandler(IRunQueries queries) : IRequestHandler<GetRunStatusQuery, Result<RunStatusView>>
{
    public async Task<Result<RunStatusView>> Handle(GetRunStatusQuery request, CancellationToken cancellationToken) =>
        await queries.GetStatusAsync(request.RunId, cancellationToken) is { } view
            ? view
            : OrchestrationErrors.RunNotFound;
}
