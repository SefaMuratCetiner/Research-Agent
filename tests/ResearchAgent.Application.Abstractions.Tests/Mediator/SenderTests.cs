using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Mediator;

public sealed class SenderTests
{
    [Fact]
    public async Task Publish_runs_every_handler_for_the_event_type_in_order()
    {
        var calls = new List<string>();
        var services = new MapServiceProvider
        {
            [typeof(IEnumerable<IDomainEventHandler<SampleEvent>>)] = new IDomainEventHandler<SampleEvent>[]
            {
                new SampleEventHandler("first", calls),
                new SampleEventHandler("second", calls),
            },
        };

        await new Sender(services).PublishDomainEventAsync(new SampleEvent(Guid.NewGuid()), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], calls);
    }

    [Fact]
    public async Task Publish_without_handlers_does_nothing() =>
        await new Sender(new MapServiceProvider()).PublishDomainEventAsync(new SampleEvent(Guid.NewGuid()), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Send_runs_the_registered_handler()
    {
        var services = new MapServiceProvider
        {
            [typeof(IRequestHandler<SampleQuery, Result<int>>)] = new SampleQueryHandler(),
            [typeof(IEnumerable<IPipelineBehavior<SampleQuery, Result<int>>>)] = Array.Empty<IPipelineBehavior<SampleQuery, Result<int>>>(),
        };

        var result = await new Sender(services).Send(new SampleQuery(7), TestContext.Current.CancellationToken);

        Assert.Equal(7, result.Value);
    }
}
