using System.Text.Json;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Common;

/// <summary>Parses structured model output. Schemas make it valid JSON; this guards the shape anyway.</summary>
public static class ModelJson
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public static Result<T> Parse<T>(TextGenerationResult result)
        where T : class
    {
        try
        {
            var value = JsonSerializer.Deserialize<T>(StripFence(result.Text), _options);
            return value is null ? AgentErrors.InvalidModelOutput : value;
        }
        catch (JsonException ex)
        {
            return AgentErrors.InvalidModelOutput.WithMessage($"The {typeof(T).Name} output was not valid JSON: {ex.Message}");
        }
    }

    private static string StripFence(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var start = trimmed.IndexOf('\n');
        var end = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        return start >= 0 && end > start ? trimmed[(start + 1)..end] : trimmed;
    }
}
