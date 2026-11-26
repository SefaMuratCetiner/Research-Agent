using Provenance.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Shared;
using ResearchAgent.Contracts.Sources;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Contracts.Usage;
using ResearchAgent.SharedKernel;

namespace Provenance.Application.RecordMessage;

/// <summary>Appends the message under its run: the run id it carries, or the correlation id it travelled with.</summary>
public sealed class RecordMessageHandler(ILedger ledger, IClock clock) : ICommandHandler<RecordMessageCommand>
{
    public async Task<Result> Handle(RecordMessageCommand request, CancellationToken cancellationToken)
    {
        await ledger.AppendAsync(request.MessageId, RunIdOf(request.Message) ?? request.CorrelationId, request.Message, clock.UtcNow, cancellationToken);
        return Result.Success();
    }

    internal static Guid? RunIdOf(IIntegrationMessage message) => message switch
    {
        ResearchRunStartedV1 m => m.RunId,
        ResearchRunCompletedV1 m => m.RunId,
        SourcesCapturedV1 m => m.RunId,
        TokenUsageRecordedV1 m => m.RunId,
        AgentStepCompletedV1 m => m.RunId,
        AgentStepFailedV1 m => m.RunId,
        _ => null,
    };
}
