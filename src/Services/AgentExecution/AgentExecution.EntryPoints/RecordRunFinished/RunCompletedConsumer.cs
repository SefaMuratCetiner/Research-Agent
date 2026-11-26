using AgentExecution.Application.RecordRunFinished;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.SharedKernel;

namespace AgentExecution.EntryPoints.RecordRunFinished;

/// <summary>A run ended, for any reason, including cancellation: stop the steps of it that are still running.</summary>
public sealed class RunCompletedConsumer(ISender sender) : IMessageHandler<ResearchRunCompletedV1>
{
    public Task<Result> HandleAsync(ResearchRunCompletedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new RecordRunFinishedCommand(message.RunId, message.CompletedAt), cancellationToken);
}
