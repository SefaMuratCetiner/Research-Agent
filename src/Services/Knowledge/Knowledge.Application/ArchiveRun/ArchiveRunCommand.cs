using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Runs;

namespace Knowledge.Application.ArchiveRun;

public sealed record ArchiveRunCommand(ResearchRunCompletedV1 Run) : ICommand;
