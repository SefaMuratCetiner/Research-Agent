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

public sealed class FetchOptions
{
    public const string SectionName = "Fetch";

    public int MaxBytes { get; set; } = 5 * 1024 * 1024;
    public int TimeoutSeconds { get; set; } = 20;
    public int MaxRedirects { get; set; } = 5;
    public string UserAgent { get; set; } = "ResearchAgentV4/1.0 (research bot; respects robots.txt)";

    /// <summary>The agent token matched against robots.txt groups.</summary>
    public string RobotsAgentToken { get; set; } = "ResearchAgentV4";

    /// <summary>
    /// Send fetches through the system proxy. Off in production, where the fetcher connects directly and checks every
    /// address it connects to. With a proxy, addresses are checked by DNS before each request instead.
    /// </summary>
    public bool UseSystemProxy { get; set; }

    public IEnumerable<string> Validate()
    {
        if (MaxBytes is < 10_000 or > 50 * 1024 * 1024)
        {
            yield return "Fetch:MaxBytes must be between 10 kB and 50 MB.";
        }

        if (TimeoutSeconds is < 1 or > 120)
        {
            yield return "Fetch:TimeoutSeconds must be between 1 and 120.";
        }

        if (MaxRedirects is < 0 or > 10)
        {
            yield return "Fetch:MaxRedirects must be between 0 and 10.";
        }
    }
}
