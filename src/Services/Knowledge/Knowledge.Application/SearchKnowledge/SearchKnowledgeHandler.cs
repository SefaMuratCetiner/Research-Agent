using Knowledge.Application.Common;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.SearchKnowledge;

/// <summary>Hybrid recall: full-text and vector rankings fused by reciprocal rank. Works on text alone when embeddings are unavailable.</summary>
public sealed class SearchKnowledgeHandler(IKnowledgeStore store, ITextEmbedder embedder) : IQueryHandler<SearchKnowledgeQuery, KnowledgeSearchResponse>
{
    public async Task<Result<KnowledgeSearchResponse>> Handle(SearchKnowledgeQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return KnowledgeErrors.QueryRequired;
        }

        float[]? vector = null;
        try
        {
            var embedded = await embedder.EmbedAsync([request.Query], cancellationToken);
            if (embedded.IsSuccess && embedded.Value.Vectors.Count == 1)
            {
                vector = embedded.Value.Vectors[0];
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Embedding is an improvement, not a requirement: fall back to full-text recall.
        }

        var hits = await store.SearchAsync(request.Query, vector, Math.Clamp(request.Top, 1, 50), cancellationToken);
        return new KnowledgeSearchResponse(hits);
    }
}
