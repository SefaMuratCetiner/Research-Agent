using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Web;
using Sources.Application.SearchWeb;

namespace Sources.EntryPoints.SearchWeb;

/// <summary>POST /search: a web search through the configured provider.</summary>
public sealed class SearchWebEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/search", async (SearchRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchWebQuery(request.Query, request.MaxResults), ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Search");
}
