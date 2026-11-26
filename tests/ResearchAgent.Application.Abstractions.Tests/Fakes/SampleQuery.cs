using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed record SampleQuery(int Id) : IQuery<int>;
