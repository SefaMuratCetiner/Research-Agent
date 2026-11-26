using ResearchAgent.Contracts.Runs;

namespace AgentExecution.Tests.Fakes;

internal static class Data
{
    public static FindingV1 Finding(string claim = "Claim.", string quote = "A quote long enough.", string provider = "anthropic", Guid? snapshot = null) =>
        new(Guid.NewGuid(), claim, quote, snapshot ?? Guid.NewGuid(), 0, quote.Length, "https://example.org", "Example", DateTimeOffset.UnixEpoch, "sha256:x", provider);
}
