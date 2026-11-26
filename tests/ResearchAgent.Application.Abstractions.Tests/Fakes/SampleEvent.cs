using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed record SampleEvent(Guid Id) : IDomainEvent;
