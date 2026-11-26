using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ResearchAgent.Contracts;
using ResearchAgent.Contracts.Http;

namespace ResearchAgent.IntegrationTests;

[Collection(nameof(SystemCollection))]
public sealed class ResearchRunTests(SystemFixture system)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> StartAsync(string question, decimal budget = 0.50m, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/research-runs") { Content = JsonContent.Create(new { question, budgetUsd = budget }) };
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        using var response = await system.Api.SendAsync(request, Ct);
        Assert.True(response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("runId").GetGuid();
    }

    private async Task<JsonElement> WaitForEndAsync(Guid runId, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(90));
        while (true)
        {
            var status = await system.Api.GetFromJsonAsync<JsonElement>($"/research-runs/{runId}", Json, Ct);
            if (status.GetProperty("completedAt").ValueKind != JsonValueKind.Null)
            {
                return status;
            }

            Assert.True(DateTime.UtcNow < deadline, "The run did not finish in time: " + status);
            await Task.Delay(250, Ct);
        }
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string what, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for " + what);
            await Task.Delay(200, Ct);
        }
    }

    [Fact]
    public async Task A_run_completes_with_a_checked_report_whose_every_citation_is_in_its_snapshot()
    {
        var runId = await StartAsync("What is new in Widget 10?", 0.40m, key: "it-" + Guid.NewGuid());
        var status = await WaitForEndAsync(runId);

        Assert.Equal("completed", status.GetProperty("status").GetString());
        Assert.True(status.GetProperty("spentUsd").GetDecimal() <= 0.40m);

        var report = (await system.Api.GetFromJsonAsync<ReportV1>($"/research-runs/{runId}/report", Json, Ct))!;
        var sentences = report.Sections.SelectMany(s => s.Sentences).ToList();
        Assert.DoesNotContain(sentences, s => s.Text.StartsWith("Overreach", StringComparison.Ordinal)); // Removed by the check.
        Assert.All(sentences.Where(s => s.FindingIds.Count > 0), s => Assert.Equal(SentenceChecks.Supported, s.CheckStatus));
        Assert.Contains(sentences, s => s.CheckStatus == SentenceChecks.NotFactual);
        Assert.NotEmpty(report.Citations);
        Assert.DoesNotContain(report.Citations, c => c.Quote.Contains("aliens", StringComparison.Ordinal)); // Invented quotes never get in.

        var cited = sentences.SelectMany(s => s.FindingIds).ToHashSet();
        Assert.Equal(cited, report.Citations.Select(c => c.FindingId).ToHashSet());

        foreach (var citation in report.Citations)
        {
            var snapshot = (await system.Sources.GetFromJsonAsync<SnapshotResponse>($"/snapshots/{citation.SnapshotId}", Json, Ct))!;
            Assert.Equal(citation.Quote, snapshot.Text[citation.StartOffset..citation.EndOffset]);
            Assert.Equal(citation.ContentHash, snapshot.ContentHash);
            using var match = await system.Sources.PostAsJsonAsync($"/snapshots/{citation.SnapshotId}/match",
                new QuoteMatchRequest(citation.Quote, citation.StartOffset, citation.EndOffset), Ct);
            Assert.True((await match.Content.ReadFromJsonAsync<QuoteMatchResponse>(Json, Ct))!.Matched);
        }

        // The same idempotency key returns the same run instead of starting (and paying for) another.
        await WaitUntilAsync(async () => (await system.Knowledge.GetAsync($"/reports/{runId}", Ct)).IsSuccessStatusCode, "the report to be archived");
    }

    [Fact]
    public async Task The_same_idempotency_key_returns_the_existing_run()
    {
        var key = "it-" + Guid.NewGuid();
        var first = await StartAsync("Does Widget 10 have long-term support?", key: key);
        var second = await StartAsync("Does Widget 10 have long-term support?", key: key);
        Assert.Equal(first, second);
        await WaitForEndAsync(first);
    }

    [Fact]
    public async Task The_event_stream_replays_progress_and_ends_with_the_run()
    {
        var runId = await StartAsync("When was Widget 10 released?");
        await WaitForEndAsync(runId);

        using var stream = await system.Api.GetStreamAsync($"/research-runs/{runId}/events", Ct);
        using var reader = new StreamReader(stream);
        var body = await reader.ReadToEndAsync(Ct);
        Assert.Contains("event: ", body, StringComparison.Ordinal);
        Assert.Contains("id: ", body, StringComparison.Ordinal);
        Assert.Contains("event: run_finished", body, StringComparison.Ordinal);

        // Resuming after the last event returns nothing more, and the stream closes because the run is over.
        using var resume = new HttpRequestMessage(HttpMethod.Get, $"/research-runs/{runId}/events");
        var lastId = body.Split('\n').Where(l => l.StartsWith("id: ", StringComparison.Ordinal)).Last()[4..];
        resume.Headers.Add("Last-Event-ID", lastId);
        using var resumed = await system.Api.SendAsync(resume, Ct);
        Assert.DoesNotContain("event: ", await resumed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_later_run_reuses_verified_findings_from_an_earlier_one()
    {
        var firstId = await StartAsync("What is new in Widget 10 features?");
        await WaitForEndAsync(firstId);
        var first = (await system.Api.GetFromJsonAsync<ReportV1>($"/research-runs/{firstId}/report", Json, Ct))!;
        await WaitUntilAsync(async () => (await system.Knowledge.GetAsync($"/reports/{firstId}", Ct)).IsSuccessStatusCode, "archive");

        var secondId = await StartAsync("What is new in Widget 10 features?");
        await WaitForEndAsync(secondId);
        var second = (await system.Api.GetFromJsonAsync<ReportV1>($"/research-runs/{secondId}/report", Json, Ct))!;

        Assert.NotEmpty(first.Citations.Select(c => c.FindingId).Intersect(second.Citations.Select(c => c.FindingId)));
    }

    [Fact]
    public async Task Unknown_runs_and_bad_requests_are_problem_details()
    {
        using var missing = await system.Api.GetAsync($"/research-runs/{Guid.NewGuid()}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("orchestration.run_not_found", await missing.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.True(Guid.TryParse(missing.Headers.GetValues("X-Correlation-Id").Single(), out _));

        var correlationId = Guid.NewGuid();
        using var withId = new HttpRequestMessage(HttpMethod.Get, $"/research-runs/{Guid.NewGuid()}");
        withId.Headers.Add("X-Correlation-Id", correlationId.ToString());
        using var echoed = await system.Api.SendAsync(withId, Ct);
        Assert.Equal(correlationId.ToString(), echoed.Headers.GetValues("X-Correlation-Id").Single());

        using var tooRich = await system.Api.PostAsJsonAsync("/research-runs", new { question = "q", budgetUsd = 0.75m }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooRich.StatusCode);
        using var tooPoor = await system.Api.PostAsJsonAsync("/research-runs", new { question = "q", budgetUsd = 0.01m }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooPoor.StatusCode);
        using var empty = await system.Api.PostAsJsonAsync("/research-runs", new { question = "" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task A_worker_that_dies_mid_step_is_resumed_and_replays_calls_it_already_paid_for()
    {
        // The model fake is shared by the whole collection, so count from here: earlier runs already made summary calls.
        var summariesBefore = system.Models.Count("summary");
        system.Models.HoldKind = "summary";
        var runId = await StartAsync("Is Widget 10 faster than Widget 9?");
        await WaitUntilAsync(() => Task.FromResult(system.Models.Count("summary") > summariesBefore), "the report check to reach the summary", 60);

        var plans = system.Models.Count("plan");
        var checks = system.Models.Count("check");
        await system.KillAgentAsync();
        system.Models.HoldKind = null;
        await system.StartAgentAsync();

        var status = await WaitForEndAsync(runId);
        Assert.Equal("completed", status.GetProperty("status").GetString());
        Assert.Equal(plans, system.Models.Count("plan"));    // Finished steps are not redone.
        Assert.Equal(checks, system.Models.Count("check"));  // The sentence check was stored, so the resumed step replayed it.
    }
}
