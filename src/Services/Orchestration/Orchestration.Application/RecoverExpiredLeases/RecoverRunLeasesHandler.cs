using Orchestration.Application.RunProgress;
using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using Orchestration.Domain.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RecoverExpiredLeases;

public sealed class RecoverRunLeasesHandler(
    IResearchRunRepository runs,
    RunProgression progression,
    IClock clock,
    RunPolicies policies) : ICommandHandler<RecoverRunLeasesCommand, int>
{
    public async Task<Result<int>> Handle(RecoverRunLeasesCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetAsync(request.RunId, cancellationToken);
        if (run is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var redispatch = run.RenewExpiredLeases(clock.UtcNow, policies);
        var saved = await progression.AdvanceAndSaveAsync(run, redispatch, cancellationToken);
        return saved.IsFailure ? saved.Error : redispatch.Count;
    }
}
