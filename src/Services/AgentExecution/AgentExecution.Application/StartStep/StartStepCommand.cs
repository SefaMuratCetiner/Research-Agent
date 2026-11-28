using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Common;

namespace AgentExecution.Application.StartStep;

/// <summary>Tell the orchestrator that a worker picked up this step command, so its lease runs from now.</summary>
public sealed record StartStepCommand(IIntegrationMessage Step) : ICommand;
