using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai;

/// <summary>A request after routing: provider and model are chosen.</summary>
public sealed record ProviderRequest(string Model, string? Effort, TextGenerationRequest Request);

public sealed record ProviderResponse(string Text, long InputTokens, long OutputTokens);

/// <summary>One model provider. Implementations translate to the provider SDK and map refusals and truncation.</summary>
public interface IModelProvider
{
    string Name { get; }
    Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken);
}
