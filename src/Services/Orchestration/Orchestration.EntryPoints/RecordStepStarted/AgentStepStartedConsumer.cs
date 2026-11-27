using Orchestration.Application.RecordStepStarted;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace Orchestration.EntryPoints.RecordStepStarted;

/// <summary>A worker started a step: its lease now runs from here.</summary>
public sealed class AgentStepStartedConsumer(ISender sender) : IMessageHandler<AgentStepStartedV1>
{
    public Task<Result> HandleAsync(AgentStepStartedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordStepStartedCommand(message), cancellationToken);
}
