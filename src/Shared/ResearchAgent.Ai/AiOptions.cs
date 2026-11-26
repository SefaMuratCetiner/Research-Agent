using Microsoft.Extensions.Options;

namespace ResearchAgent.Ai;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public ProviderOptions Anthropic { get; set; } = new();
    public ProviderOptions OpenAI { get; set; } = new();

    /// <summary>Purpose (plan, extract, judge, synthesize) to provider and model.</summary>
    public Dictionary<string, RouteOptions> Routes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Model id to price. Every routed model and the embedding model must have one.</summary>
    public Dictionary<string, ModelPrice> Prices { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public EmbeddingOptions Embedding { get; set; } = new();

    /// <summary>Characters per token used to estimate input tokens before a call. Lower is more conservative.</summary>
    public double CharactersPerToken { get; set; } = 3.0;

    /// <summary>Purposes that must run on a different provider from each other, such as extract and judge.</summary>
    public List<string[]> CrossProviderPairs { get; set; } = [];
}

public sealed class ProviderOptions
{
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 180;
}

public sealed class RouteOptions
{
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    /// <summary>low, medium, high, xhigh or max. Empty leaves the model default.</summary>
    public string? Effort { get; set; }
}

public sealed class ModelPrice
{
    public decimal InputPerMillionUsd { get; set; }
    public decimal OutputPerMillionUsd { get; set; }
}

public sealed class EmbeddingOptions
{
    public string Provider { get; set; } = ProviderNames.OpenAI;
    public string Model { get; set; } = "text-embedding-3-small";
    public int Dimensions { get; set; } = 1536;
}

public static class ProviderNames
{
    public const string Anthropic = "anthropic";
    public const string OpenAI = "openai";
}

/// <summary>Fails startup when routing, prices or the cross-provider rule are wrong.</summary>
public sealed class AiOptionsValidator : IValidateOptions<AiOptions>
{
    public ValidateOptionsResult Validate(string? name, AiOptions options)
    {
        var failures = new List<string>();
        foreach (var (purpose, route) in options.Routes)
        {
            if (route.Provider is not (ProviderNames.Anthropic or ProviderNames.OpenAI))
            {
                failures.Add($"Route '{purpose}' has unknown provider '{route.Provider}'.");
            }

            if (string.IsNullOrWhiteSpace(route.Model))
            {
                failures.Add($"Route '{purpose}' has no model.");
            }
            else if (!options.Prices.ContainsKey(route.Model))
            {
                failures.Add($"Model '{route.Model}' (route '{purpose}') has no price in Ai:Prices.");
            }

            if (route.Effort is { Length: > 0 } effort && effort is not ("low" or "medium" or "high" or "xhigh" or "max"))
            {
                failures.Add($"Route '{purpose}' has unknown effort '{effort}'.");
            }
        }

        foreach (var pair in options.CrossProviderPairs)
        {
            if (pair.Length == 2
                && options.Routes.TryGetValue(pair[0], out var a)
                && options.Routes.TryGetValue(pair[1], out var b)
                && string.Equals(a.Provider, b.Provider, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"Routes '{pair[0]}' and '{pair[1]}' must use different providers.");
            }
        }

        if (options.CharactersPerToken is <= 0 or > 10)
        {
            failures.Add("Ai:CharactersPerToken must be between 0 and 10.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
