using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.RecoverExpiredLeases;

/// <summary>Sends again every step whose worker went quiet past its lease, for one run.</summary>
public sealed record RecoverRunLeasesCommand(Guid RunId) : IRequest<Result<int>>, ITransactionalRequest;

public sealed class RecoverRunLeasesHandler(
    IResearchRunRepository runs,
    RunProgression progression,
    IClock clock,
    RunPolicies policies) : IRequestHandler<RecoverRunLeasesCommand, Result<int>>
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

/// <summary>Lists runs with expired leases. The job then recovers each in its own transaction.</summary>
public sealed record FindRunsWithExpiredLeasesQuery(int Limit = 50) : IRequest<Result<IReadOnlyList<Guid>>>;

public sealed class FindRunsWithExpiredLeasesHandler(IRunQueries queries, IClock clock)
    : IRequestHandler<FindRunsWithExpiredLeasesQuery, Result<IReadOnlyList<Guid>>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(FindRunsWithExpiredLeasesQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.FindRunsWithExpiredLeasesAsync(clock.UtcNow, request.Limit, cancellationToken));
}
