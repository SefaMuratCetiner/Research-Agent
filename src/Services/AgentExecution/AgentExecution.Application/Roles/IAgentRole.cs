using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Roles;

/// <summary>One stateless agent role. It reads only its command and the ports; it never touches run state.</summary>
public interface IAgentRole<in TCommand>
    where TCommand : IIntegrationMessage
{
    Task<Result<StepOutputV1>> ExecuteAsync(TCommand command, CancellationToken cancellationToken);
}
