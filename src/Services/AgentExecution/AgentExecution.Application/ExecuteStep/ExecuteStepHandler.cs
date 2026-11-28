using AgentExecution.Application.Common;
using AgentExecution.Application.Roles;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>Picks the role for the step command and runs it through the step executor.</summary>
public sealed class ExecuteStepHandler(StepExecutor executor, IEnumerable<IAgentRole> roles) : ICommandHandler<ExecuteStepCommand>
{
    public Task<Result> Handle(ExecuteStepCommand request, CancellationToken cancellationToken) =>
        roles.FirstOrDefault(r => r.CanHandle(request.Step)) is { } role
            ? executor.ExecuteAsync(request.Step, role, request.LastDelivery, cancellationToken)
            : Task.FromResult(Result.Failure(AgentErrors.UnknownStep));
}
