using Orchestration.Application.Shared;
using Orchestration.Domain.ResearchRuns;
using Orchestration.Domain.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RecordStepStarted;

/// <summary>
/// Starts the step's lease when the worker starts the attempt. The orchestrator's own clock is used, not the worker's,
/// so a clock difference between services can't shorten the lease.
/// </summary>
public sealed class RecordStepStartedHandler(IResearchRunRepository runs, IClock clock, RunPolicies policies)
    : ICommandHandler<RecordStepStartedCommand>
{
    public async Task<Result> Handle(RecordStepStartedCommand request, CancellationToken cancellationToken)
    {
        var message = request.Started;
        var run = await runs.GetAsync(message.RunId, cancellationToken);
        if (run is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var started = run.MarkStepStarted(message.StepId, message.Attempt, clock.UtcNow, policies);
        return started.IsFailure ? started : await runs.SaveAsync(run, cancellationToken);
    }
}
