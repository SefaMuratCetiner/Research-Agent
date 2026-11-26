using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

/// <summary>One dispatched unit of agent work. Its reservation counts against the run's budget until it settles.</summary>
public sealed class RunStep : Entity<Guid>
{
    private RunStep(Guid id, StepRole role, StepStatus status, int attempt, string? subQuestion, IReadOnlyList<string> queries,
        Money reserved, Money charged, DateTimeOffset dispatchedAt, DateTimeOffset leaseUntil, DateTimeOffset? completedAt,
        string? errorCode)
        : base(id)
    {
        Role = role;
        Status = status;
        Attempt = attempt;
        SubQuestion = subQuestion;
        Queries = queries;
        Reserved = reserved;
        Charged = charged;
        DispatchedAt = dispatchedAt;
        LeaseUntil = leaseUntil;
        CompletedAt = completedAt;
        ErrorCode = errorCode;
    }

    public StepRole Role { get; }
    public StepStatus Status { get; private set; }
    public int Attempt { get; private set; }
    public string? SubQuestion { get; }
    public IReadOnlyList<string> Queries { get; }
    public Money Reserved { get; }
    public Money Charged { get; private set; }
    public DateTimeOffset DispatchedAt { get; private set; }
    public DateTimeOffset LeaseUntil { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? ErrorCode { get; private set; }

    public bool IsOpen => Status == StepStatus.Dispatched;

    /// <summary>What the step still holds against the budget: its reservation while open, nothing once settled.</summary>
    public Money OpenReservation => IsOpen ? Reserved : Money.Zero;

    internal static RunStep Dispatch(Guid id, StepRole role, Money reserved, DateTimeOffset now, TimeSpan lease,
        string? subQuestion = null, IReadOnlyList<string>? queries = null) =>
        new(id, role, StepStatus.Dispatched, 1, subQuestion, queries ?? [], reserved, Money.Zero, now, now + lease, null, null);

    public static RunStep Rehydrate(Guid id, StepRole role, StepStatus status, int attempt, string? subQuestion,
        IReadOnlyList<string> queries, Money reserved, Money charged, DateTimeOffset dispatchedAt, DateTimeOffset leaseUntil,
        DateTimeOffset? completedAt, string? errorCode) =>
        new(id, role, status, attempt, subQuestion, queries, reserved, charged, dispatchedAt, leaseUntil, completedAt, errorCode);

    internal void Complete(Money cost, DateTimeOffset now)
    {
        Status = StepStatus.Completed;
        Charged += cost;
        CompletedAt = now;
    }

    internal void Fail(Money cost, string errorCode, DateTimeOffset now)
    {
        Status = StepStatus.Failed;
        Charged += cost;
        ErrorCode = errorCode;
        CompletedAt = now;
    }

    internal void Redispatch(DateTimeOffset now, TimeSpan lease)
    {
        Attempt++;
        DispatchedAt = now;
        LeaseUntil = now + lease;
    }
}
