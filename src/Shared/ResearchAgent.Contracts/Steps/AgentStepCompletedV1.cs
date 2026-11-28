using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Steps;

/// <summary>Result from Agent Execution to Orchestration: the step finished with output.</summary>
public sealed record AgentStepCompletedV1(
    Guid RunId, Guid StepId, int Attempt, string Role, StepOutputV1 Output, UsageV1 Usage) : IIntegrationMessage;
