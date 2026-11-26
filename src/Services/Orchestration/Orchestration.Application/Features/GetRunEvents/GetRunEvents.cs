using Orchestration.Application.Abstractions;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.GetRunEvents;

/// <summary>Progress events after a sequence number, for SSE resume with Last-Event-ID.</summary>
public sealed record GetRunEventsQuery(Guid RunId, long AfterSequence, int Limit = 100) : IRequest<Result<RunEventsPage>>;

public sealed record RunEventsPage(IReadOnlyList<RunEventView> Events, bool RunFinished);

public sealed class GetRunEventsHandler(IRunQueries queries) : IRequestHandler<GetRunEventsQuery, Result<RunEventsPage>>
{
    public async Task<Result<RunEventsPage>> Handle(GetRunEventsQuery request, CancellationToken cancellationToken)
    {
        var status = await queries.GetStatusAsync(request.RunId, cancellationToken);
        if (status is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var events = await queries.GetEventsAsync(request.RunId, request.AfterSequence, request.Limit, cancellationToken);
        var finished = status.CompletedAt is not null;
        return new RunEventsPage(events, finished);
    }
}
