using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Providers;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.IntegrationTests.Fakes;

/// <summary>
/// Plays every model role from the prompt it receives. Quotes are copied from the page text, so they verify; one
/// invented quote per page must be dropped; one overreaching report sentence must be removed by the check.
/// </summary>
public sealed partial class FakeModels
{
    /// <summary>Calls per run and kind. Keyed by run, so each test counts only the calls of the runs it started.</summary>
    private readonly ConcurrentDictionary<(Guid RunId, string Kind), int> _calls = new();

    /// <summary>Calls of this kind wait until cancelled: a worker that dies in the middle of a step.</summary>
    public string? HoldKind { get; set; }

    public int Count(Guid runId, string kind) => _calls.GetValueOrDefault((runId, kind));

    /// <summary>The run id is the first segment of every call key.</summary>
    internal static Guid RunIdOf(TextGenerationRequest request) =>
        request.CallKey.Length >= 32 && Guid.TryParseExact(request.CallKey[..32], "N", out var runId) ? runId : Guid.Empty;

    /// <summary>plan, extract, verify, check, summary or report.</summary>
    internal static string KindOf(TextGenerationRequest request) => request.JsonSchemaName switch
    {
        "research_plan" => "plan",
        "extracted_findings" => "extract",
        "research_report" => "report",
        "verdicts" when request.SystemPrompt.Contains("summary of a research report", StringComparison.Ordinal) => "summary",
        "verdicts" when request.SystemPrompt.Contains("sentences of a research report", StringComparison.Ordinal) => "check",
        "verdicts" => "verify",
        _ => request.JsonSchemaName,
    };

    public IModelProvider Provider(string name) => new Fake(this, name);

    private sealed class Fake(FakeModels models, string name) : IModelProvider
    {
        public string Name => name;

        public async Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken)
        {
            var schema = request.Request.JsonSchemaName;
            var kind = KindOf(request.Request);
            models._calls.AddOrUpdate((RunIdOf(request.Request), kind), 1, (_, n) => n + 1);
            if (models.HoldKind == kind)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            var prompt = request.Request.Messages[^1].Content;
            object answer = schema switch
            {
                "research_plan" => Plan(prompt),
                "extracted_findings" => Extract(prompt),
                "verdicts" => Verdicts(prompt),
                "research_report" => Report(prompt),
                _ => throw new InvalidOperationException("Unexpected schema " + schema),
            };
            return new ProviderResponse(JsonSerializer.Serialize(answer, _json), 500, 200);
        }
    }

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private static object Plan(string prompt)
    {
        var reuse = RecalledLabel().Matches(prompt).Select(m => m.Groups[1].Value).ToArray();
        return new
        {
            subQuestions = new[]
            {
                new { subQuestion = "When was Widget 10 released?", queries = new[] { "widget 10 release date" } },
                new { subQuestion = "What is new in Widget 10?", queries = new[] { "widget 10 features" } },
            },
            reuse,
        };
    }

    private static object Extract(string prompt)
    {
        var page = prompt[(prompt.IndexOf("<page>", StringComparison.Ordinal) + 6)..prompt.IndexOf("</page>", StringComparison.Ordinal)];
        var sentences = Sentence().Matches(page).Select(m => m.Value.Trim()).Where(s => s.Length > 20).Take(2).ToList();
        var findings = sentences.Select(s => new { claim = "Per the source: " + s, quote = s }).ToList();
        findings.Add(new { claim = "Invented.", quote = "Widget 10 was released in the year 1999 by aliens." });
        return new { findings };
    }

    private static object Verdicts(string prompt)
    {
        var items = Item().Matches(prompt).Select(m => (Number: int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), Body: m.Groups[2].Value));
        return new
        {
            verdicts = items.Select(i => new
            {
                item = i.Number,
                verdict = i.Body.Contains("Overreach", StringComparison.Ordinal) ? "unsupported"
                    : i.Body.Contains("<evidence>", StringComparison.Ordinal) ? "supported" : "not_factual",
            }).ToArray(),
        };
    }

    private static object Report(string prompt)
    {
        var labels = FindingLabel().Matches(prompt).Select(m => m.Groups[1].Value).Distinct().ToList();
        return new
        {
            title = "Widget 10",
            summary = "Widget 10 shipped with long-term support.",
            sections = new[]
            {
                new
                {
                    heading = "Findings",
                    sentences = labels.Select(l => new { text = "Statement backed by " + l + ".", findings = new[] { l } })
                        .Append(new { text = "Overreach: Widget 10 is the best product ever made.", findings = new[] { labels[0] } })
                        .Append(new { text = "In summary:", findings = Array.Empty<string>() })
                        .ToArray(),
                },
            },
        };
    }

    [GeneratedRegex(@"^R(\d+):", RegexOptions.Multiline)]
    private static partial Regex RecalledLabel();

    [GeneratedRegex(@"^(F\d+):", RegexOptions.Multiline)]
    private static partial Regex FindingLabel();

    [GeneratedRegex(@"[^.\n]+\.")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"<item number=""(\d+)"">(.*?)</item>", RegexOptions.Singleline)]
    private static partial Regex Item();
}
