using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

public sealed record StepDispatched(Guid RunId, RunStep Step) : IDomainEvent;
