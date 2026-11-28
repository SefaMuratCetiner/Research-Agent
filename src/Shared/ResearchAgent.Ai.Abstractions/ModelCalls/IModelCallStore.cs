namespace ResearchAgent.Ai.Abstractions.ModelCalls;

public interface IModelCallStore
{
    Task<StoredModelCall?> FindAsync(string callKey, CancellationToken cancellationToken);
    Task SaveAsync(StoredModelCall modelCall, CancellationToken cancellationToken);
}
