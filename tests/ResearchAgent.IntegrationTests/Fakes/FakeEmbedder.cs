using System.Security.Cryptography;
using System.Text;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.IntegrationTests.Fakes;

/// <summary>Deterministic bag-of-words vectors: similar texts get similar vectors.</summary>
public sealed class FakeEmbedder : ITextEmbedder
{
    public int Dimensions => 1536;

    public Task<Result<EmbeddingResult>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        var vectors = texts.Select(text =>
        {
            var v = new float[Dimensions];
            foreach (var word in text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var bucket = BitConverter.ToUInt32(SHA256.HashData(Encoding.UTF8.GetBytes(word)), 0) % Dimensions;
                v[bucket] += 1;
            }

            var norm = MathF.Sqrt(v.Sum(x => x * x));
            return norm == 0 ? v : v.Select(x => x / norm).ToArray();
        }).ToList();
        return Task.FromResult(Result.Success(new EmbeddingResult(vectors, "fake", 0, Money.Zero)));
    }
}
