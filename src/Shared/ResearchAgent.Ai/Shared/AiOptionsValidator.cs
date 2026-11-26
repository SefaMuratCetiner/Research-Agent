using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Providers;

namespace ResearchAgent.Ai.Shared;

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
