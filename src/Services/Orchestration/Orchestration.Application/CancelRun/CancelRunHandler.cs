using Orchestration.Application.RunProgress;
using Orchestration.Application.Shared;
using Orchestration.Domain.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.CancelRun;

public sealed class CancelRunHandler(IResearchRunRepository runs, RunProgression progression, IClock clock)
    : ICommandHandler<CancelRunCommand>
{
    public async Task<Result> Handle(CancelRunCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetAsync(request.RunId, cancellationToken);
        if (run is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var cancelled = run.Cancel(clock.UtcNow);
        return cancelled.IsFailure ? cancelled : await progression.AdvanceAndSaveAsync(run, [], cancellationToken);
    }
}
