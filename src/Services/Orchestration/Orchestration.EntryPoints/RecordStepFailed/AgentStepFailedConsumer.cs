using Orchestration.Application.RecordStepFailed;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace Orchestration.EntryPoints.RecordStepFailed;

/// <summary>A worker gave up on a step: the run decides whether to retry it, skip it or fail.</summary>
public sealed class AgentStepFailedConsumer(ISender sender) : IMessageHandler<AgentStepFailedV1>
{
    public Task<Result> HandleAsync(AgentStepFailedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordStepFailedCommand(message), cancellationToken);
}
