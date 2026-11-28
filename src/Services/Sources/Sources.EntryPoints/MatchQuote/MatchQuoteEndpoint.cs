using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Web;
using Sources.Application.MatchQuote;
using Sources.EntryPoints.Common;

namespace Sources.EntryPoints.MatchQuote;

/// <summary>POST /snapshots/{id}/match: whether the stored text at the offsets is the quote.</summary>
public sealed class MatchQuoteEndpoint : IEndpoint<SnapshotsGroup>
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/{id:guid}/match", async (Guid id, QuoteMatchRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new MatchQuoteQuery(id, request.Quote, request.StartOffset, request.EndOffset), ct)).ToHttp(r => TypedResults.Ok(r)));
}
