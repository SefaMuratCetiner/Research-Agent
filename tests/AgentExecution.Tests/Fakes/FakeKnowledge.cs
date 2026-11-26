using AgentExecution.Application.Shared;
using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Fakes;

internal sealed class FakeKnowledge(params FindingV1[] findings) : IKnowledgeGateway
{
    public Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<KnowledgeHit>>(findings.Select(f => new KnowledgeHit(f, Guid.NewGuid(), 1)).ToList()));
}
