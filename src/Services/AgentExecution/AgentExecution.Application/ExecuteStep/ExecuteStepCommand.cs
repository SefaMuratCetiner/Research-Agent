using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Common;

namespace AgentExecution.Application.ExecuteStep;

/// <summary>Run the role for one step command. On the last delivery, outages are reported as a failed step instead of retried.</summary>
public sealed record ExecuteStepCommand(IIntegrationMessage Step, bool LastDelivery) : ICommand;
