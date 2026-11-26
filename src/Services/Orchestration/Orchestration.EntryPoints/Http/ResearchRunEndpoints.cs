using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Orchestration.Application.Abstractions;
using Orchestration.Application.Features.CancelRun;
using Orchestration.Application.Features.GetReport;
using Orchestration.Application.Features.GetRunEvents;
using Orchestration.Application.Features.GetRunStatus;
using Orchestration.Application.Features.StartResearchRun;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Web;

namespace Orchestration.EntryPoints.Http;

/// <summary>Request body of POST /research-runs. Shape checks only; business rules live in the use case.</summary>
public sealed record StartResearchRunBody(string? Question, decimal? BudgetUsd);

public sealed record StartResearchRunAccepted(Guid RunId, string Status, string Events, string Report);

public static class ResearchRunEndpoints
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);

    public static IEndpointRouteBuilder MapResearchRunEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup("/research-runs").WithTags("Research runs");

        runs.MapPost("/", StartAsync)
            .Produces<StartResearchRunAccepted>(StatusCodes.Status202Accepted)
            .Produces<StartResearchRunAccepted>(StatusCodes.Status200OK)
            .ProducesValidationProblem();
        runs.MapGet("/{runId:guid}", GetStatusAsync).Produces<RunStatusView>();
        runs.MapGet("/{runId:guid}/report", GetReportAsync).Produces(StatusCodes.Status200OK, contentType: "application/json");
        runs.MapGet("/{runId:guid}/events", StreamEvents).Produces(StatusCodes.Status200OK, contentType: "text/event-stream");
        runs.MapPost("/{runId:guid}/cancel", CancelAsync).Produces(StatusCodes.Status202Accepted);
        return app;
    }

    internal static async Task<IResult> StartAsync(
        StartResearchRunBody body,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Question))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["question"] = ["The question is required."] });
        }

        var result = await sender.Send(new StartResearchRunCommand(body.Question, body.BudgetUsd, idempotencyKey), cancellationToken);
        return result.ToHttp(started =>
        {
            var location = $"/research-runs/{started.RunId}";
            var payload = new StartResearchRunAccepted(started.RunId, location, location + "/events", location + "/report");
            return started.Created ? TypedResults.Accepted(location, payload) : TypedResults.Ok(payload);
        });
    }

    internal static async Task<IResult> GetStatusAsync(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new GetRunStatusQuery(runId), cancellationToken)).ToHttp(view => TypedResults.Ok(view));

    internal static async Task<IResult> GetReportAsync(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new GetReportQuery(runId), cancellationToken))
            .ToHttp(view => TypedResults.Text(view.ReportJson, "application/json"));

    internal static async Task<IResult> CancelAsync(Guid runId, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new CancelRunCommand(runId), cancellationToken)).ToHttp(() => TypedResults.Accepted($"/research-runs/{runId}"));

    internal static async Task<IResult> StreamEvents(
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

                await signal.WaitAsync(runId, HeartbeatInterval, cancellationToken);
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
