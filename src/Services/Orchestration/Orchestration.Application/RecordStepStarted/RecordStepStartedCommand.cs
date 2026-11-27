using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Steps;

namespace Orchestration.Application.RecordStepStarted;

public sealed record RecordStepStartedCommand(AgentStepStartedV1 Started) : ICommand;
