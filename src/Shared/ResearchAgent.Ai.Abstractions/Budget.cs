using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai;

/// <summary>
/// The spending cap of the current step. Every priced call reserves its worst-case cost first, then commits the
/// actual cost. A reservation that would pass the cap is refused.
/// </summary>
public interface IBudgetMeter
{
    Money Cap { get; }
    Money Spent { get; }
    Money Reserved { get; }
    Money Remaining { get; }
    Result TryReserve(Money amount);
    void Commit(Money reserved, Money actual);
    void Release(Money reserved);
}

/// <summary>Thread-safe meter for one step. Parallel calls inside the step share it.</summary>
public sealed class StepBudgetMeter(Money cap) : IBudgetMeter
{
    private readonly Lock _gate = new();
    private Money _spent = Money.Zero;
    private Money _reserved = Money.Zero;

    public Money Cap { get; } = cap;

    public Money Spent { get { lock (_gate) { return _spent; } } }

    public Money Reserved { get { lock (_gate) { return _reserved; } } }

    public Money Remaining { get { lock (_gate) { return Cap - _spent - _reserved; } } }

    public Result TryReserve(Money amount)
    {
        lock (_gate)
        {
            if (_spent + _reserved + amount > Cap)
            {
                return AiErrors.BudgetExceeded;
            }

            _reserved += amount;
            return Result.Success();
        }
    }

    public void Commit(Money reserved, Money actual)
    {
        lock (_gate)
        {
            _reserved -= reserved;
            _spent += actual;
        }
    }

    public void Release(Money reserved)
    {
        lock (_gate)
        {
            _reserved -= reserved;
        }
    }
}

/// <summary>One priced call, collected per step and reported as usage.</summary>
public sealed record UsageRecord(
    string Purpose,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    int Searches,
    Money Cost,
    bool CacheHit);

public interface IUsageRecorder
{
    void Record(UsageRecord record);
}

public sealed class UsageCollector : IUsageRecorder
{
    private readonly Lock _gate = new();
    private readonly List<UsageRecord> _records = [];

    public void Record(UsageRecord record)
    {
        lock (_gate)
        {
            _records.Add(record);
        }
    }

    public IReadOnlyList<UsageRecord> Records { get { lock (_gate) { return _records.ToList(); } } }
}

/// <summary>A stored model response, keyed by the deterministic call key.</summary>
public sealed record StoredModelCall(
    string CallKey,
    string Purpose,
    string Provider,
    string Model,
    string ResponseText,
    long InputTokens,
    long OutputTokens,
    Money Cost,
    long LatencyMilliseconds,
    DateTimeOffset CreatedAt);

public interface IModelCallStore
{
    Task<StoredModelCall?> FindAsync(string callKey, CancellationToken cancellationToken);
    Task SaveAsync(StoredModelCall call, CancellationToken cancellationToken);
}
