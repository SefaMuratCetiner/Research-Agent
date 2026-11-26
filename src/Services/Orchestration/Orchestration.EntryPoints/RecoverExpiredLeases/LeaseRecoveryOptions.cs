namespace Orchestration.EntryPoints.RecoverExpiredLeases;

public sealed class LeaseRecoveryOptions
{
    public const string SectionName = "Orchestration:LeaseRecovery";
    public int IntervalSeconds { get; set; } = 30;
    public int BatchSize { get; set; } = 50;
}
