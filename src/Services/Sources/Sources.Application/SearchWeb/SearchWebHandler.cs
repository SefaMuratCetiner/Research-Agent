using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.SharedKernel;
using Sources.Application.Common;

namespace Sources.Application.SearchWeb;

/// <summary>A web search through the configured provider, with the query trimmed and the result count capped.</summary>
public sealed class SearchWebHandler(IWebSearch search) : IQueryHandler<SearchWebQuery, SearchResponse>
{
    public const int MaxResultsLimit = 20;

    public async Task<Result<SearchResponse>> Handle(SearchWebQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return SourcesErrors.QueryRequired;
        }

        var query = request.Query.Trim();
        if (query.Length > 400)
        {
            query = query[..400];
        }

        var result = await search.SearchAsync(query, Math.Clamp(request.MaxResults, 1, MaxResultsLimit), cancellationToken);
        return result.IsFailure ? result.Error : new SearchResponse(result.Value.Results, result.Value.SearchesBilled);
    }
}
