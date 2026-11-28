using Orchestration.Domain.ResearchRuns;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Common;

/// <summary>Loads and saves whole <see cref="ResearchRun"/> aggregates inside the current unit of work.</summary>
public interface IResearchRunRepository
{
    Task<ResearchRun?> GetAsync(Guid runId, CancellationToken cancellationToken);
    Task<ResearchRun?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Inserts a new run or updates an existing one if storage still holds the loaded version.</summary>
    Task<Result> SaveAsync(ResearchRun run, CancellationToken cancellationToken);
}
