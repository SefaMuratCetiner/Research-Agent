using ResearchAgent.Application.Abstractions.Transactions;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class CountingUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public int Rollbacks { get; private set; }

    public bool HasCommitted => Commits > 0;

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        Commits++;
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken)
    {
        Rollbacks++;
        return Task.CompletedTask;
    }
}
