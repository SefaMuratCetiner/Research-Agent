using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

/// <summary>A step completed or failed. <paramref name="RunCharged"/> is the run's total spend once this step is charged.</summary>
public sealed record StepSettled(Guid RunId, Guid StepId, StepRole Role, StepStatus Status, Money Charged, Money RunCharged) : IDomainEvent;
