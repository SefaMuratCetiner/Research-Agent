namespace Sources.Adapters;

public sealed class TavilyOptions
{
    public const string SectionName = "Tavily";

    /// <summary>Secret. Supplied by an Aspire parameter or user secrets, never committed.</summary>
    public string? ApiKey { get; set; }

    public string BaseUrl { get; set; } = "https://api.tavily.com";

    /// <summary><c>basic</c> costs one credit per search, <c>advanced</c> two.</summary>
    public string SearchDepth { get; set; } = "basic";

    public int TimeoutSeconds { get; set; } = 30;
}
