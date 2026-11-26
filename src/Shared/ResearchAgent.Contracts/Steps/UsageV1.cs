namespace ResearchAgent.Contracts.Steps;

public sealed record UsageV1(decimal CostUsd, long InputTokens, long OutputTokens, int Searches)
{
    public static UsageV1 None { get; } = new(0m, 0, 0, 0);
}
