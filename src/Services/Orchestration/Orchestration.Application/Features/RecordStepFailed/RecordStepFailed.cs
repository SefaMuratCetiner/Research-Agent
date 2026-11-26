using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.RecordStepFailed;

public sealed record RecordStepFailedCommand(AgentStepFailedV1 Failure) : IRequest<Result>, ITransactionalRequest;

public sealed class RecordStepFailedHandler(IResearchRunRepository runs, RunProgression progression, IClock clock)
    : IRequestHandler<RecordStepFailedCommand, Result>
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
