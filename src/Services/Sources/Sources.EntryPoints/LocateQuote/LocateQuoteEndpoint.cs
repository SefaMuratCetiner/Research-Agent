using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Web;
using Sources.Application.LocateQuote;
using Sources.EntryPoints.Common;

namespace Sources.EntryPoints.LocateQuote;

/// <summary>POST /snapshots/{id}/locate: where a quote occurs in the stored text.</summary>
public sealed class LocateQuoteEndpoint : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/{id:guid}/locate", async (Guid id, QuoteLocateRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new LocateQuoteQuery(id, request.Quote), ct)).ToHttp(r => TypedResults.Ok(r)));
}
