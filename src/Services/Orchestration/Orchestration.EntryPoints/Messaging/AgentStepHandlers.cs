using Orchestration.Application.Features.RecordStepCompleted;
using Orchestration.Application.Features.RecordStepFailed;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace Orchestration.EntryPoints.Messaging;

/// <summary>A worker finished a step: hand the result to the run.</summary>
public sealed class AgentStepCompletedHandler(ISender sender) : IMessageHandler<AgentStepCompletedV1>
{
    public Task<Result> HandleAsync(AgentStepCompletedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordStepCompletedCommand(message), cancellationToken);
}

/// <summary>A worker gave up on a step: the run decides whether to retry it, skip it or fail.</summary>
public sealed class AgentStepFailedHandler(ISender sender) : IMessageHandler<AgentStepFailedV1>
{
    public Task<Result> HandleAsync(AgentStepFailedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordStepFailedCommand(message), cancellationToken);
}
