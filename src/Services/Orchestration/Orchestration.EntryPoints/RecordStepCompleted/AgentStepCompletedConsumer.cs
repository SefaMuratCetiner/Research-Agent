using Orchestration.Application.RecordStepCompleted;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace Orchestration.EntryPoints.RecordStepCompleted;

/// <summary>A worker finished a step: hand the result to the run.</summary>
public sealed class AgentStepCompletedConsumer(ISender sender) : IMessageHandler<AgentStepCompletedV1>
{
    public Task<Result> HandleAsync(AgentStepCompletedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordStepCompletedCommand(message), cancellationToken);
}
