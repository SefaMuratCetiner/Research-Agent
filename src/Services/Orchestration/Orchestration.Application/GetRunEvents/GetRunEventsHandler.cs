using Orchestration.Application.Common;
using Orchestration.Domain.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.GetRunEvents;

public sealed class GetRunEventsHandler(IRunQueries queries, IRunEventSignal signal) : IQueryHandler<GetRunEventsQuery, RunEventsPage>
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
        if (events.Count == 0 && !finished && request.WaitUpTo is { } wait)
        {
            await signal.WaitAsync(request.RunId, wait, cancellationToken);
            events = await queries.GetEventsAsync(request.RunId, request.AfterSequence, request.Limit, cancellationToken);
            finished = (await queries.GetStatusAsync(request.RunId, cancellationToken))?.CompletedAt is not null;
        }

        return new RunEventsPage(events, finished);
    }
}
