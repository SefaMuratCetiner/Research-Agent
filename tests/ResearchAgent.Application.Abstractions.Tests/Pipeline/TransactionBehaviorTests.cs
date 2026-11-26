using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Pipeline;

public sealed class TransactionBehaviorTests
{
    [Fact]
    public async Task A_successful_command_commits()
    {
        var unitOfWork = new CountingUnitOfWork();
        var behavior = new TransactionBehavior<SampleCommand, Result>(unitOfWork);

        await behavior.Handle(new SampleCommand("a"), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        Assert.Equal(1, unitOfWork.Commits);
        Assert.Equal(0, unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task A_failed_command_rolls_back()
    {
        var unitOfWork = new CountingUnitOfWork();
        var behavior = new TransactionBehavior<SampleCommand, Result>(unitOfWork);

        await behavior.Handle(new SampleCommand("a"), () => Task.FromResult(Result.Failure(SampleErrors.NotFound)), TestContext.Current.CancellationToken);

        Assert.Equal(0, unitOfWork.Commits);
        Assert.Equal(1, unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task A_query_never_commits()
    {
        var unitOfWork = new CountingUnitOfWork();
        var behavior = new TransactionBehavior<SampleQuery, Result<int>>(unitOfWork);

        await behavior.Handle(new SampleQuery(1), () => Task.FromResult(Result.Failure<int>(SampleErrors.NotFound)), TestContext.Current.CancellationToken);

        Assert.Equal(0, unitOfWork.Commits + unitOfWork.Rollbacks);
    }
}
