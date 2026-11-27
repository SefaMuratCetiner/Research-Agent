using AgentExecution.Application.StartStep;
using AgentExecution.Tests.Fakes;
using ResearchAgent.Contracts.Steps;

namespace AgentExecution.Tests.Application.StartStep;

public sealed class StartStepHandlerTests
{
    [Fact]
    public async Task Queues_a_start_notice_for_the_attempt()
    {
        var outbox = new RecordingOutbox();
        var clock = new FixedClock();
        var run = Guid.NewGuid();
        var step = Guid.NewGuid();

        var result = await new StartStepHandler(outbox, clock)
            .Handle(new StartStepCommand(new ExecutePlannerV1(run, step, 2, "Q", 0.03m)), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var started = Assert.IsType<AgentStepStartedV1>(Assert.Single(outbox.Messages));
        Assert.Equal((run, step, 2, AgentRoles.Planner, clock.UtcNow), (started.RunId, started.StepId, started.Attempt, started.Role, started.StartedAt));
    }
}
