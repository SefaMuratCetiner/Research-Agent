using Knowledge.Application.ArchiveRun;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.MessageHandling;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.SharedKernel;

namespace Knowledge.EntryPoints.ArchiveRun;

/// <summary>A run finished: archive its report and findings.</summary>
public sealed class ResearchRunCompletedConsumer(ISender sender) : IMessageHandler<ResearchRunCompletedV1>
{
    public Task<Result> HandleAsync(ResearchRunCompletedV1 message, MessageContext context, CancellationToken cancellationToken) =>
        sender.Send(new ArchiveRunCommand(message), cancellationToken);
}
