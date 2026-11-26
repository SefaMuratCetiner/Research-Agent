using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ResearchAgent.Ai;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Steps;

/// <summary>Name-based ids: the same inputs give the same id, so a resumed step produces the same findings.</summary>
public static class DeterministicGuid
{
    public static Guid From(params string[] parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', parts)));
        var span = bytes.AsSpan(0, 16);
        span[6] = (byte)((span[6] & 0x0F) | 0x80); // version 8 (custom)
        span[8] = (byte)((span[8] & 0x3F) | 0x80); // RFC 9562 variant
        return new Guid(span, bigEndian: true);
    }
}

/// <summary>Deterministic keys of model and search calls: run, step, purpose and item. Not the attempt.</summary>
public static class CallKeys
{
    public static string For(Guid runId, Guid stepId, string purpose, string item) =>
        $"{runId:N}:{stepId:N}:{purpose}:{Hash(item)}";

    private static string Hash(string item) =>
        item.Length <= 40 && item.All(char.IsAsciiLetterOrDigit) ? item : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(item)))[..32];
}

/// <summary>Parses structured model output. Schemas make it valid JSON; this guards the shape anyway.</summary>
public static class ModelJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static Result<T> Parse<T>(TextGenerationResult result)
        where T : class
    {
        try
        {
            var value = JsonSerializer.Deserialize<T>(StripFence(result.Text), Options);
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

/// <summary>Runs work items with a parallelism limit and keeps their order.</summary>
public static class Parallel
{
    public static async Task<IReadOnlyList<TResult>> MapAsync<TItem, TResult>(
        IReadOnlyList<TItem> items, int parallelism, Func<TItem, CancellationToken, Task<TResult>> work, CancellationToken cancellationToken)
    {
        using var gate = new SemaphoreSlim(parallelism);
        var tasks = items.Select(async item =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                return await work(item, cancellationToken);
            }
            finally
            {
                gate.Release();
            }
        });
        return await Task.WhenAll(tasks);
    }
}
