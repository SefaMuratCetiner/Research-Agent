using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Steps;

/// <summary>
/// A worker picked up an attempt of a step. Sent at once, not with the result, so the orchestrator starts the step's
/// lease when work begins rather than while the command waits in the queue.
/// </summary>
public sealed record AgentStepStartedV1(Guid RunId, Guid StepId, int Attempt, string Role, DateTimeOffset StartedAt) : IIntegrationMessage;
