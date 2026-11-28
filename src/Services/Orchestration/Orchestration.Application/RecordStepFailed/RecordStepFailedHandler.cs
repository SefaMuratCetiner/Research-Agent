using Orchestration.Application.Common;
using Orchestration.Application.RunProgress;
using Orchestration.Domain.Common;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RecordStepFailed;

public sealed class RecordStepFailedHandler(IResearchRunRepository runs, RunProgression progression, IClock clock)
    : ICommandHandler<RecordStepFailedCommand>
{
    public async Task<Result> Handle(RecordStepFailedCommand request, CancellationToken cancellationToken)
    {
        var message = request.Failure;
        var run = await runs.GetAsync(message.RunId, cancellationToken);
        if (run is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var recorded = run.RecordStepFailure(message.StepId, message.Attempt, message.ErrorCode,
            ContractMapping.Cost(message.Usage), clock.UtcNow);
        return recorded.IsFailure ? recorded : await progression.AdvanceAndSaveAsync(run, [], cancellationToken);
    }
}
