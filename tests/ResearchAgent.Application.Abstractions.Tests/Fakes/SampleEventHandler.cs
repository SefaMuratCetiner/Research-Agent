using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

/// <summary>Records its name on every call, so a test can check the dispatch order.</summary>
public sealed class SampleEventHandler(string name, List<string> calls) : IDomainEventHandler<SampleEvent>
{
    public SampleEventHandler()
        : this("default", [])
    {
    }

    public Task HandleAsync(SampleEvent domainEvent, CancellationToken cancellationToken)
    {
        calls.Add(name);
        return Task.CompletedTask;
    }
}
