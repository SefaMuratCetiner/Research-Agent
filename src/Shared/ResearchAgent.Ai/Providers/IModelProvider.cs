using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Providers;

/// <summary>One model provider. Implementations translate to the provider SDK and map refusals and truncation.</summary>
public interface IModelProvider
{
    string Name { get; }
    Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken);
}
