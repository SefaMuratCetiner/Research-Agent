using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.Common;
using Orchestration.Application.GetRunEvents;
using Orchestration.EntryPoints.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.GetRunEvents;

/// <summary>GET /research-runs/{runId}/events: server-sent progress events, resumable with Last-Event-ID.</summary>
public sealed class StreamRunEventsEndpoint : IEndpoint<ResearchRunsGroup>
{
    private static readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(15);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/{runId:guid}/events", Handle).Produces(StatusCodes.Status200OK, contentType: "text/event-stream");

    internal static async Task<IResult> Handle(
        Guid runId,
        [FromHeader(Name = "Last-Event-ID")] string? lastEventId,
        ISender sender,
        IRunEventSignal signal,
        CancellationToken cancellationToken)
    {
        var after = long.TryParse(lastEventId, out var parsed) && parsed > 0 ? parsed : 0;

        // Read the first page before streaming, so an unknown run is a 404 rather than an empty stream.
        var first = await sender.Send(new GetRunEventsQuery(runId, after), cancellationToken);
        if (first.IsFailure)
        {
            return ResultHttp.Problem(first.Error);
        }

        return TypedResults.ServerSentEvents(ReadEvents(runId, after, first.Value, sender, signal, cancellationToken));
    }

    internal static async IAsyncEnumerable<SseItem<string>> ReadEvents(
        Guid runId,
        long after,
        RunEventsPage first,
        ISender sender,
        IRunEventSignal signal,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var page = first;
        while (!cancellationToken.IsCancellationRequested)
        {
            foreach (var item in page.Events)
            {
                after = item.Sequence;
                yield return new SseItem<string>(item.DataJson, item.Type) { EventId = item.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            }

            if (page.Events.Count == 0)
            {
                if (page.RunFinished)
                {
                    yield break;
                }

                await signal.WaitAsync(runId, _heartbeatInterval, cancellationToken);
            }

            var next = await sender.Send(new GetRunEventsQuery(runId, after), cancellationToken);
            if (next.IsFailure)
            {
                yield break;
            }

            page = next.Value;
        }
    }
}
