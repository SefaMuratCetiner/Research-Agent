using System.Text;
using AgentExecution.Application.Common;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Application.Roles;

/// <summary>
/// Batched support judgements on the judge route. The caller names the provider to avoid, so the model that wrote a
/// claim never grades it.
/// </summary>
public sealed class Judge(ITextGenerator models, AgentExecutionOptions options)
{
    public const string Supported = "supported";
    public const string Partial = "partial";
    public const string Unsupported = "unsupported";
    public const string NotFactual = "not_factual";

    internal const string Schema =
        """
        {"type":"object","additionalProperties":false,"required":["verdicts"],"properties":{
          "verdicts":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["item","verdict"],
            "properties":{"item":{"type":"integer"},"verdict":{"type":"string","enum":["supported","partial","unsupported","not_factual"]}}}}}}
        """;

    public sealed record Item(string Statement, IReadOnlyList<string> Evidence);

    /// <summary>One verdict per item, and the provider that judged (null when nothing was judged).</summary>
    public sealed record Verdicts(IReadOnlyList<string> Values, string? Provider);

    /// <summary>
    /// Returns one verdict per item, in order. Items the model skipped count as unsupported. A failed batch fails the
    /// whole call, except a budget refusal after some batches: those items are unsupported.
    /// </summary>
    public async Task<Result<Verdicts>> JudgeAsync(
        string systemPrompt, IReadOnlyList<Item> items, string callKeyPrefix, string? avoidProvider, CancellationToken cancellationToken)
    {
        var verdicts = Enumerable.Repeat(Unsupported, items.Count).ToArray();
        var batches = items.Select((item, index) => (item, index)).Chunk(options.JudgeBatchSize).ToList();
        var results = await BoundedParallel.MapAsync(batches, options.MaxParallelism, async (batch, ct) =>
        {
            var prompt = new StringBuilder();
            for (var i = 0; i < batch.Length; i++)
            {
                prompt.Append("<item number=\"").Append(i + 1).AppendLine("\">");
                prompt.Append("<statement>").Append(batch[i].item.Statement).AppendLine("</statement>");
                foreach (var evidence in batch[i].item.Evidence)
                {
                    prompt.Append("<evidence>").Append(evidence).AppendLine("</evidence>");
                }

                prompt.AppendLine("</item>");
            }

            var key = callKeyPrefix + ":" + string.Join(',', batch.Select(b => b.index));
            var generated = await models.GenerateAsync(new TextGenerationRequest(
                key, Purposes.Judge, systemPrompt, [new ChatMessage(ChatRole.User, prompt.ToString())],
                options.JudgeMaxOutputTokens, Schema, "verdicts", avoidProvider), ct);
            if (generated.IsFailure)
            {
                return Result.Failure<(string Provider, (int Index, string Verdict)[] Items)>(generated.Error);
            }

            var parsed = ModelJson.Parse<JudgeOutput>(generated.Value);
            if (parsed.IsFailure)
            {
                return Result.Failure<(string Provider, (int Index, string Verdict)[] Items)>(parsed.Error);
            }

            var judged = (parsed.Value.Verdicts ?? [])
                .Where(v => v.Item >= 1 && v.Item <= batch.Length)
                .GroupBy(v => v.Item)
                .Select(g => (batch[g.Key - 1].index, Normalize(g.First().Verdict)))
                .ToArray();
            return Result.Success<(string Provider, (int Index, string Verdict)[] Items)>((generated.Value.Provider, judged));
        }, cancellationToken);

        var anySucceeded = results.Any(r => r.IsSuccess);
        string? provider = null;
        foreach (var result in results)
        {
            if (result.IsFailure)
            {
                if (result.Error == AiErrors.BudgetExceeded && anySucceeded)
                {
                    continue;
                }

                return result.Error;
            }

            provider ??= result.Value.Provider;
            foreach (var (index, verdict) in result.Value.Items)
            {
                verdicts[index] = verdict;
            }
        }

        return new Verdicts(verdicts, provider);
    }

    private static string Normalize(string verdict) => verdict switch
    {
        Supported or Partial or NotFactual => verdict,
        _ => Unsupported,
    };

    internal sealed record JudgeOutput(IReadOnlyList<VerdictOutput>? Verdicts);

    internal sealed record VerdictOutput(int Item, string Verdict);
}
