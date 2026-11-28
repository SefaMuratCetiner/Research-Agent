using ResearchAgent.Contracts.Common;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Roles;

/// <summary>One stateless agent role, seen without its command type, so a single step handler can pick it.</summary>
public interface IAgentRole
{
    bool CanHandle(IIntegrationMessage command);

    Task<Result<StepOutputV1>> ExecuteAsync(IIntegrationMessage command, CancellationToken cancellationToken);
}

/// <summary>One stateless agent role. It reads only its command and the ports; it never touches run state.</summary>
public interface IAgentRole<in TCommand> : IAgentRole
    where TCommand : IIntegrationMessage
{
    Task<Result<StepOutputV1>> ExecuteAsync(TCommand command, CancellationToken cancellationToken);

    bool IAgentRole.CanHandle(IIntegrationMessage command) => command is TCommand;

    Task<Result<StepOutputV1>> IAgentRole.ExecuteAsync(IIntegrationMessage command, CancellationToken cancellationToken) =>
        ExecuteAsync((TCommand)command, cancellationToken);
}
