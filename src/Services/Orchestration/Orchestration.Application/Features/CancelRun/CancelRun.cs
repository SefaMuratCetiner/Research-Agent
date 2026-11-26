using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.CancelRun;

public sealed record CancelRunCommand(Guid RunId) : IRequest<Result>, ITransactionalRequest;

public sealed class CancelRunHandler(IResearchRunRepository runs, RunProgression progression, IClock clock)
    : IRequestHandler<CancelRunCommand, Result>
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
