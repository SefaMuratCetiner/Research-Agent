using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;

namespace Sources.Application.Features;

public sealed class SearchWebHandler(IWebSearch search)
{
    public const int MaxResultsLimit = 20;

    public async Task<Result<SearchResponse>> Handle(SearchRequest request, CancellationToken cancellationToken)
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
