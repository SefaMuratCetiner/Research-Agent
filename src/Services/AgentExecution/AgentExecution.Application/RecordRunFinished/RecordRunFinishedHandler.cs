using AgentExecution.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.RecordRunFinished;

/// <summary>Marks the run finished, so every attempt of its open steps is refused its next reservation.</summary>
public sealed class RecordRunFinishedHandler(IStepBudgetLedger ledger) : ICommandHandler<RecordRunFinishedCommand>
{
    public async Task<Result> Handle(RecordRunFinishedCommand request, CancellationToken cancellationToken)
    {
        await ledger.MarkRunFinishedAsync(request.RunId, request.FinishedAt, cancellationToken);
        return Result.Success();
    }
}
