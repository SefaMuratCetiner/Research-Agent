using AgentExecution.Application.Common;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Fakes;

/// <summary>The step budget ledger in memory, with the same rules as the Postgres one.</summary>
internal sealed class InMemoryStepBudgetLedger : IStepBudgetLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Row> _steps = [];
    private readonly HashSet<Guid> _finishedRuns = [];

    private sealed class Row(Guid runId, Money cap)
    {
        public Guid RunId { get; } = runId;
        public Money Cap { get; } = cap;
        public Money Spent { get; set; } = Money.Zero;
        public Money Reserved { get; set; } = Money.Zero;
        public bool Closed { get; set; }
    }

    public Money SpentOf(Guid stepId)
    {
        lock (_gate) { return _steps[stepId].Spent; }
    }

    public Task<StepBudgetState> OpenAsync(Guid runId, Guid stepId, Money cap, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_steps.TryGetValue(stepId, out var row))
            {
                row = new Row(runId, cap);
                _steps[stepId] = row;
            }

            return Task.FromResult(_finishedRuns.Contains(runId) ? StepBudgetState.RunFinished
                : row.Closed ? StepBudgetState.Closed
                : StepBudgetState.Open);
        }
    }

    public Task<ReserveOutcome> TryReserveAsync(Guid stepId, Money amount, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _steps[stepId];
            if (row.Closed || _finishedRuns.Contains(row.RunId))
            {
                return Task.FromResult(ReserveOutcome.Stopped);
            }

            if (row.Spent + row.Reserved + amount > row.Cap)
            {
                return Task.FromResult(ReserveOutcome.OverCap);
            }

            row.Reserved += amount;
            return Task.FromResult(ReserveOutcome.Reserved);
        }
    }

    public Task CommitAsync(Guid stepId, Money reserved, Money actual, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _steps[stepId];
            row.Reserved -= reserved;
            row.Spent += actual;
        }

        return Task.CompletedTask;
    }

    public Task ReleaseAsync(Guid stepId, Money reserved, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _steps[stepId].Reserved -= reserved;
        }

        return Task.CompletedTask;
    }

    public Task<Money> RemainingAsync(Guid stepId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _steps[stepId];
            return Task.FromResult(row.Cap - row.Spent - row.Reserved);
        }
    }

    public Task<Money?> CloseAsync(Guid stepId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _steps[stepId];
            if (row.Closed)
            {
                return Task.FromResult<Money?>(null);
            }

            row.Closed = true;
            return Task.FromResult<Money?>(row.Spent + row.Reserved);
        }
    }

    public Task MarkRunFinishedAsync(Guid runId, DateTimeOffset finishedAt, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _finishedRuns.Add(runId);
        }

        return Task.CompletedTask;
    }
}
