using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.TextGeneration;

/// <summary>Generates text with whichever provider and model the purpose is routed to.</summary>
public interface ITextGenerator
{
    Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken);
}
