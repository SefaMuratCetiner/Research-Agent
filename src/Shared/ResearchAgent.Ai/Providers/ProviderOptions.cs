namespace ResearchAgent.Ai.Providers;

public sealed class ProviderOptions
{
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 180;
}
