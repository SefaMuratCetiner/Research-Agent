using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed record SampleCommand(string Name) : ICommand;
