using Knowledge.Application.SearchKnowledge;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.Web;

namespace Knowledge.EntryPoints.SearchKnowledge;

/// <summary>POST /knowledge/search: recall past findings by meaning and text.</summary>
public sealed class SearchKnowledgeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/knowledge/search", async (KnowledgeSearchRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchKnowledgeQuery(request.Query, request.Top), ct)).ToHttp(r => TypedResults.Ok(r))).WithTags("Knowledge");
}
