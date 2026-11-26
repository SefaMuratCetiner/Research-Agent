namespace ResearchAgent.Ai.TextGeneration;

public sealed class RouteOptions
{
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    /// <summary>low, medium, high, xhigh or max. Empty leaves the model default.</summary>
    public string? Effort { get; set; }
}
