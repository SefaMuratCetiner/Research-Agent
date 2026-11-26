using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Steps;

namespace Orchestration.Application.RecordStepFailed;

public sealed record RecordStepFailedCommand(AgentStepFailedV1 Failure) : ICommand;
