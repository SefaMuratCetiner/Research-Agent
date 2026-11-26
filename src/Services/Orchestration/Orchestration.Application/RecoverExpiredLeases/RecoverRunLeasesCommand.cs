using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.RecoverExpiredLeases;

/// <summary>Sends again every step whose worker went quiet past its lease, for one run.</summary>
public sealed record RecoverRunLeasesCommand(Guid RunId) : ICommand<int>;
