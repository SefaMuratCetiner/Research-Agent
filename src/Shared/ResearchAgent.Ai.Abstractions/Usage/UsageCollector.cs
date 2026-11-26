namespace ResearchAgent.Ai.Abstractions.Usage;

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
