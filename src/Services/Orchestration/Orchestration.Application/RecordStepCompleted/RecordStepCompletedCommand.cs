using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Steps;

namespace Orchestration.Application.RecordStepCompleted;

/// <summary>Records a worker's result, charges its cost, and dispatches whatever the run needs next.</summary>
public sealed record RecordStepCompletedCommand(AgentStepCompletedV1 Result) : ICommand;
