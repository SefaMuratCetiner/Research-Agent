using ResearchAgent.Application.Abstractions.Mediator;

namespace AgentExecution.Application.RecordRunFinished;

/// <summary>A run ended (completed, failed or cancelled): stop its steps that are still running.</summary>
public sealed record RecordRunFinishedCommand(Guid RunId, DateTimeOffset FinishedAt) : ICommand;
