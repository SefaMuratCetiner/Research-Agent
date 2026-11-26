using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.RecoverExpiredLeases;

/// <summary>Lists runs with expired leases. The job then recovers each in its own transaction.</summary>
public sealed record FindRunsWithExpiredLeasesQuery(int Limit = 50) : IQuery<IReadOnlyList<Guid>>;
