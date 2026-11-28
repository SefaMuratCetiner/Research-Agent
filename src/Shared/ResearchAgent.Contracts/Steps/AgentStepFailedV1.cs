using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Steps;

public sealed record AgentStepFailedV1(
    Guid RunId, Guid StepId, int Attempt, string Role, string ErrorCode, string Reason, UsageV1 Usage) : IIntegrationMessage;
