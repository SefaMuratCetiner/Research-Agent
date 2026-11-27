using AgentExecution.Application.ExecuteStep;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.StartStep;

public sealed class StartStepHandler(IOutbox outbox, IClock clock) : ICommandHandler<StartStepCommand>
{
    public Task<Result> Handle(StartStepCommand request, CancellationToken cancellationToken)
    {
        var step = StepInfo.Of(request.Step);
        outbox.Enqueue(new AgentStepStartedV1(step.RunId, step.StepId, step.Attempt, step.Role, clock.UtcNow), step.RunId);
        return Task.FromResult(Result.Success());
    }
}
