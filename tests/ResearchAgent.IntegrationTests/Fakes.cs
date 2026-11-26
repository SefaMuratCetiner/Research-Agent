using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ResearchAgent.Ai;
using ResearchAgent.Contracts.Http;
using ResearchAgent.SharedKernel;
using Sources.Application;

namespace ResearchAgent.IntegrationTests;

/// <summary>A tiny web: search returns every page; fetching returns its HTML.</summary>
public sealed class FakeWeb : IWebSearch, IPageFetcher, IRobotsPolicy
{
    public ConcurrentDictionary<string, string> Pages { get; } = new()
    {
        ["https://docs.example/release"] =
            "<html><head><title>Release notes</title></head><body><main><h1>Release notes</h1>" +
            "<p>Widget 10 was released on November 11, 2025.</p><p>It is a long-term support release with three years of support.</p></main></body></html>",
        ["https://blog.example/features"] =
            "<html><head><title>Features</title></head><body><article><p>Widget 10 adds native vector search to the core library.</p>" +
            "<p>The new runtime starts up to 30 percent faster than Widget 9.</p></article><footer>Footer text</footer></body></html>",
    };

    public int SearchCount;

    public Task<Result<WebSearchResult>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref SearchCount);
        var results = Pages.Keys.Order().Select((url, i) => new SearchResultItem(url, "Result " + i, "snippet", 0.9 - i * 0.1)).Take(maxResults).ToList();
        return Task.FromResult(Result.Success(new WebSearchResult(results, 1)));
    }

    public Task<Result<FetchedPage>> FetchAsync(Uri url, CancellationToken cancellationToken) =>
        Task.FromResult(Pages.TryGetValue(url.AbsoluteUri, out var html)
            ? Result.Success(new FetchedPage(url, 200, "text/html", Encoding.UTF8.GetBytes(html), "utf-8"))
            : Result.Failure<FetchedPage>(SourcesErrors.FetchFailed));

    public Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken) => Task.FromResult(true);
}

/// <summary>
/// Plays every model role from the prompt it receives. Quotes are copied from the page text, so they verify; one
/// invented quote per page must be dropped; one overreaching report sentence must be removed by the check.
/// </summary>
public sealed partial class FakeModels
{
    public ConcurrentDictionary<string, int> Calls { get; } = new();

    /// <summary>Calls of this kind wait until cancelled: a worker that dies in the middle of a step.</summary>
    public string? HoldKind { get; set; }

    public int Count(string kind) => Calls.GetValueOrDefault(kind);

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
            models.Calls.AddOrUpdate(kind, 1, (_, n) => n + 1);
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
            return new ProviderResponse(JsonSerializer.Serialize(answer, Json), 500, 200);
        }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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

/// <summary>Deterministic bag-of-words vectors: similar texts get similar vectors.</summary>
public sealed class FakeEmbedder : ITextEmbedder
{
    public int Dimensions => 1536;

    public Task<Result<EmbeddingResult>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        var vectors = texts.Select(text =>
        {
            var v = new float[Dimensions];
            foreach (var word in text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var bucket = BitConverter.ToUInt32(SHA256.HashData(Encoding.UTF8.GetBytes(word)), 0) % Dimensions;
                v[bucket] += 1;
            }

            var norm = MathF.Sqrt(v.Sum(x => x * x));
            return norm == 0 ? v : v.Select(x => x / norm).ToArray();
        }).ToList();
        return Task.FromResult(Result.Success(new EmbeddingResult(vectors, "fake", 0, Money.Zero)));
    }
}
