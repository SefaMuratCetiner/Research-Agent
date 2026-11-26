using Knowledge.Application.Shared;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Knowledge.Application.EmbedPendingFindings;

/// <summary>Embeds findings archived without a vector. Run by a background job; a failure leaves them for the next pass.</summary>
public sealed class EmbedPendingFindingsHandler(IKnowledgeStore store, ITextEmbedder embedder) : ICommandHandler<EmbedPendingFindingsCommand, int>
{
    public async Task<Result<int>> Handle(EmbedPendingFindingsCommand request, CancellationToken cancellationToken)
    {
        var pending = await store.PendingEmbeddingsAsync(request.BatchSize, cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var embedded = await embedder.EmbedAsync(pending.Select(p => p.Text).ToList(), cancellationToken);
        if (embedded.IsFailure)
        {
            return embedded.Error;
        }

        await store.SaveEmbeddingsAsync(pending.Select((p, i) => (p.FindingId, embedded.Value.Vectors[i])).ToList(), embedded.Value.Model, cancellationToken);
        return pending.Count;
    }
}
