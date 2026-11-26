using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Embeddings;

public interface ITextEmbedder
{
    int Dimensions { get; }
    Task<Result<EmbeddingResult>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
