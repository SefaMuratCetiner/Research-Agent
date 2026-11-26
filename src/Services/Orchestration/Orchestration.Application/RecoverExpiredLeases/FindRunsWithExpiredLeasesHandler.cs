using Orchestration.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.RecoverExpiredLeases;

public sealed class FindRunsWithExpiredLeasesHandler(IRunQueries queries, IClock clock)
    : IQueryHandler<FindRunsWithExpiredLeasesQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(FindRunsWithExpiredLeasesQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.FindRunsWithExpiredLeasesAsync(clock.UtcNow, request.Limit, cancellationToken));
}
