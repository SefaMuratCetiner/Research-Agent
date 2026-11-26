using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.CancelRun;

public sealed record CancelRunCommand(Guid RunId) : ICommand;
