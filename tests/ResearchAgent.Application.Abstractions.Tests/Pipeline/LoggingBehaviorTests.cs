using ResearchAgent.Application.Abstractions.Correlation;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Pipeline;

public sealed class LoggingBehaviorTests
{
    [Fact]
    public async Task It_passes_the_response_through_and_logs_only_failures()
    {
        var log = new RecordingUseCaseLog();
        var behavior = new LoggingBehavior<SampleCommand, Result>(log, new CorrelationContext());
        var failure = Result.Failure(SampleErrors.NotFound);

        var response = await behavior.Handle(new SampleCommand("a"), () => Task.FromResult(failure), TestContext.Current.CancellationToken);
        await behavior.Handle(new SampleCommand("b"), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        Assert.Same(failure, response);
        Assert.Equal([("SampleCommand", "sample.not_found")], log.Failures);
    }
}
