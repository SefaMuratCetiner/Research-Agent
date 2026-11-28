using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Common;

/// <summary>Earlier verified findings. They never go stale, so the planner may reuse any of them.</summary>
public interface IKnowledgeGateway
{
    Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken);
}
