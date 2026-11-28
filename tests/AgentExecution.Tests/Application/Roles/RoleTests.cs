using AgentExecution.Application.Common;
using AgentExecution.Application.ExecuteStep;
using AgentExecution.Application.Roles;
using AgentExecution.Tests.Fakes;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.Contracts.Usage;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Application.Roles;

public sealed class RoleTests
{
    private static readonly AgentExecutionOptions _options = new();
    private static readonly Guid _run = Guid.NewGuid();
    private static readonly Guid _step = Guid.NewGuid();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Planner_reuses_recalled_findings_by_label_and_caps_queries()
    {
        var known = Data.Finding("Known fact.");
        var models = new ScriptedModels();
        models.Answers[Purposes.Plan] = _ => new
        {
            subQuestions = new[] { new { subQuestion = "What is new?", queries = new[] { "a", "b", "c", "d", "a" } } },
            reuse = new[] { "R1", "R9", "nonsense" },
        };

        var output = await new Planner(models, new FakeKnowledge(known), _options).ExecuteAsync(new ExecutePlannerV1(_run, _step, 1, "Question?", 0.03m), Ct);

        var plan = output.Value.Plan!;
        Assert.Equal(["a", "b", "c"], plan.SubQuestions.Single().Queries);
        Assert.Equal(known.FindingId, plan.ReusedFindings.Single().FindingId);
        Assert.Contains("R1: Known fact.", Assert.Single(models.Requests).Messages[0].Content);
    }

    [Fact]
    public async Task Sub_researcher_keeps_only_quotes_found_verbatim_in_the_snapshot()
    {
        var sources = new FakeSources();
        sources.Pages["https://a.example/1"] = "Alpha page. The release shipped in November 2025 with support for three years.";
        var models = new ScriptedModels();
        models.Answers[Purposes.Extract] = _ => new
        {
            findings = new[]
            {
                new { claim = "It shipped in November 2025.", quote = "The release shipped in November 2025" },
                new { claim = "Invented.", quote = "The release shipped in December 2030" },
            },
        };

        var output = await new SubResearcher(models, sources, _options)
            .ExecuteAsync(new ExecuteSubResearcherV1(_run, _step, 1, "Q", "When?", ["release date"], 0.05m), Ct);

        var finding = Assert.Single(output.Value.Findings!);
        Assert.Equal("The release shipped in November 2025", finding.Quote);
        var snapshot = sources.Snapshots[finding.SnapshotId];
        Assert.Equal(finding.Quote, snapshot.Text[finding.StartOffset..finding.EndOffset]);
        Assert.Equal("anthropic", finding.ExtractedByProvider);
    }

    [Fact]
    public async Task Sub_researcher_finding_ids_are_stable_across_attempts()
    {
        var sources = new FakeSources();
        sources.Pages["https://a.example/1"] = "Beta page with a quotable sentence about the topic here.";
        var models = new ScriptedModels();
        models.Answers[Purposes.Extract] = _ => new { findings = new[] { new { claim = "C.", quote = "a quotable sentence about the topic" } } };
        var researcher = new SubResearcher(models, sources, _options);

        // Same snapshot reused within a run (Sources dedupes by URL), so ids must match.
        var first = await researcher.ExecuteAsync(new ExecuteSubResearcherV1(_run, _step, 1, "Q", "S", ["q"], 0.05m), Ct);
        var id = first.Value.Findings!.Single().FindingId;
        var expected = DeterministicGuid.From(_run.ToString("N"), first.Value.Findings!.Single().SnapshotId.ToString("N"),
            first.Value.Findings!.Single().StartOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
            first.Value.Findings!.Single().EndOffset.ToString(System.Globalization.CultureInfo.InvariantCulture), "C.");
        Assert.Equal(expected, id);
    }

    [Fact]
    public async Task Verifier_checks_quotes_then_asks_a_judge_from_the_other_provider()
    {
        var sources = new FakeSources();
        var snapshotId = Guid.NewGuid();
        sources.Snapshots[snapshotId] = new(snapshotId, "https://x", "T", "A quote long enough. Another quote long enough.", "h", DateTimeOffset.UnixEpoch);
        var good = Data.Finding("Good claim.", "A quote long enough.", "anthropic", snapshotId);
        var weak = Data.Finding("Weak claim.", "A quote long enough.", "anthropic", snapshotId);
        var moved = Data.Finding("Moved.", "Not in the page at all.", "anthropic", snapshotId);
        var models = new ScriptedModels();
        models.Answers[Purposes.Judge] = r => new
        {
            verdicts = new object[] { new { item = 1, verdict = "supported" }, new { item = 2, verdict = "partial" } },
        };

        var output = await new Verifier(sources, new Judge(models, _options), _options)
            .ExecuteAsync(new ExecuteVerifierV1(_run, _step, 1, [good, weak, moved], 0.05m), Ct);

        var verdicts = output.Value.Verifications!.ToDictionary(v => v.FindingId);
        Assert.Equal(SupportVerdicts.Supported, verdicts[good.FindingId].Support);
        Assert.Equal("openai", verdicts[good.FindingId].JudgeProvider);
        Assert.Equal(SupportVerdicts.Partial, verdicts[weak.FindingId].Support);
        Assert.False(verdicts[moved.FindingId].QuoteMatched);
        Assert.All(models.Requests, r => Assert.Equal("anthropic", r.AvoidProvider));
    }

    [Fact]
    public async Task Verifier_retries_rather_than_failing_findings_when_sources_is_down()
    {
        var sources = new FakeSources { Down = true };
        var output = await new Verifier(sources, new Judge(new ScriptedModels(), _options), _options)
            .ExecuteAsync(new ExecuteVerifierV1(_run, _step, 1, [Data.Finding()], 0.05m), Ct);
        Assert.Equal(AgentErrors.SourcesUnavailable, output.Error);
    }

    [Fact]
    public async Task Synthesizer_maps_labels_to_findings_and_builds_citations_from_finding_data()
    {
        var a = Data.Finding("Fact A.", "Quote A long enough.");
        var b = Data.Finding("Fact B.", "Quote B long enough.");
        var models = new ScriptedModels();
        models.Answers[Purposes.Synthesize] = _ => new
        {
            title = "Report",
            summary = "Summary.",
            sections = new[]
            {
                new { heading = "One", sentences = new object[] { new { text = "Sentence A.", findings = new[] { "F1", "F99" } }, new { text = "Transition.", findings = Array.Empty<string>() } } },
                new { heading = "Empty", sentences = Array.Empty<object>() },
            },
        };

        var report = (await new Synthesizer(models, _options).ExecuteAsync(new ExecuteSynthesizerV1(_run, _step, 1, "Q", [a, b], 0.1m), Ct)).Value.Report!;

        var section = Assert.Single(report.Sections);
        Assert.Equal([a.FindingId], section.Sentences[0].FindingIds);
        var citation = Assert.Single(report.Citations);
        Assert.Equal(a.Quote, citation.Quote);
        Assert.Equal(a.SnapshotId, citation.SnapshotId);
    }

    [Fact]
    public async Task Report_checker_removes_unsupported_sentences_and_rebuilds_citations()
    {
        var a = Data.Finding("Fact A.", "Quote A long enough.");
        var b = Data.Finding("Fact B.", "Quote B long enough.");
        var report = new ReportV1("T", "Summary of A.",
        [
            new ReportSectionV1("S1", [new("Supported sentence.", [a.FindingId]), new("Overreach.", [b.FindingId]), new("In short:", [])]),
            new ReportSectionV1("S2", [new("Unsupported only.", [b.FindingId])]),
        ], []);
        var models = new ScriptedModels();
        models.Answers[Purposes.Judge] = r => r.CallKey.Contains("summary", StringComparison.Ordinal) || r.SystemPrompt.Contains("summary of a research report", StringComparison.Ordinal)
            ? new { verdicts = new[] { new { item = 1, verdict = "unsupported" } } }
            : new
            {
                verdicts = new[]
                {
                    new { item = 1, verdict = "supported" }, new { item = 2, verdict = "partial" },
                    new { item = 3, verdict = "not_factual" }, new { item = 4, verdict = "unsupported" },
                },
            };

        var checkedReport = (await new ReportChecker(new Judge(models, _options))
            .ExecuteAsync(new ExecuteReportCheckV1(_run, _step, 1, report, [a, b], 0.05m), Ct)).Value.Report!;

        var section = Assert.Single(checkedReport.Sections);
        Assert.Equal(["Supported sentence.", "In short:"], section.Sentences.Select(s => s.Text));
        Assert.Equal([SentenceChecks.Supported, SentenceChecks.NotFactual], section.Sentences.Select(s => s.CheckStatus!));
        Assert.Equal(a.FindingId, Assert.Single(checkedReport.Citations).FindingId);
        Assert.Equal("Supported sentence.", checkedReport.Summary); // Unsupported summary replaced by supported sentences.
    }

    [Fact]
    public async Task Report_checker_drops_citations_to_findings_that_are_not_verified()
    {
        var a = Data.Finding();
        var report = new ReportV1("T", "", [new ReportSectionV1("S", [new("Cites an unknown finding.", [Guid.NewGuid()])])], []);
        var models = new ScriptedModels();
        models.Answers[Purposes.Judge] = r => new { verdicts = new[] { new { item = 1, verdict = "supported" } } };

        var result = await new ReportChecker(new Judge(models, _options)).ExecuteAsync(new ExecuteReportCheckV1(_run, _step, 1, report, [a], 0.05m), Ct);
        Assert.Equal(AgentErrors.ReportUnsupported, result.Error); // Supported needs at least one valid citation.
    }

    [Fact]
    public async Task Executor_reports_expected_failures_and_retries_outages_until_the_last_delivery()
    {
        var failing = new ScriptedModels();
        failing.Answers[Purposes.Plan] = _ => AiErrors.Refused;
        var outbox = new RecordingOutbox();
        var usage = new UsageCollector();
        var executor = new StepExecutor(new StepScope(new InMemoryStepBudgetLedger()), usage, outbox, new FixedClock());

        var reported = await executor.ExecuteAsync(new ExecutePlannerV1(_run, _step, 1, "Q", 0.03m), new Planner(failing, new FakeKnowledge(), _options), lastDelivery: false, Ct);
        Assert.True(reported.IsSuccess);
        var failed = Assert.IsType<AgentStepFailedV1>(Assert.Single(outbox.Messages));
        Assert.Equal(AiErrors.Refused.Code, failed.ErrorCode);

        var down = new FakeSources { Down = true };
        var retry = await new StepExecutor(new StepScope(new InMemoryStepBudgetLedger()), new UsageCollector(), new RecordingOutbox(), new FixedClock())
            .ExecuteAsync(new ExecuteVerifierV1(_run, _step, 1, [Data.Finding()], 0.05m), new Verifier(down, new Judge(failing, _options), _options), lastDelivery: false, Ct);
        Assert.Equal(ErrorType.Unexpected, retry.Error.Type);

        var lastOutbox = new RecordingOutbox();
        var last = await new StepExecutor(new StepScope(new InMemoryStepBudgetLedger()), new UsageCollector(), lastOutbox, new FixedClock())
            .ExecuteAsync(new ExecuteVerifierV1(_run, _step, 1, [Data.Finding()], 0.05m), new Verifier(down, new Judge(failing, _options), _options), lastDelivery: true, Ct);
        Assert.True(last.IsSuccess);
        Assert.IsType<AgentStepFailedV1>(Assert.Single(lastOutbox.Messages));
    }

    [Fact]
    public async Task Executor_publishes_usage_per_call_and_the_step_total_across_attempts()
    {
        var models = new ScriptedModels();
        models.Answers[Purposes.Plan] = _ => new { subQuestions = new[] { new { subQuestion = "S", queries = new[] { "q" } } }, reuse = Array.Empty<string>() };
        var usage = new UsageCollector();
        usage.Record(new UsageRecord(Purposes.Plan, "anthropic", "m", 100, 50, 0, Money.FromUsd(0.004m), false));
        var outbox = new RecordingOutbox();
        var ledger = new InMemoryStepBudgetLedger();
        var step = Guid.NewGuid();

        // An earlier attempt of the same step already spent 0.006; the step total covers every attempt.
        await ledger.OpenAsync(_run, step, Money.FromUsd(0.03m), DateTimeOffset.UtcNow, Ct);
        await ledger.CommitAsync(step, Money.Zero, Money.FromUsd(0.006m), Ct);

        await new StepExecutor(new StepScope(ledger), usage, outbox, new FixedClock())
            .ExecuteAsync(new ExecutePlannerV1(_run, step, 2, "Q", 0.03m), new Planner(models, new FakeKnowledge(), _options), false, Ct);

        Assert.Single(outbox.Messages.OfType<TokenUsageRecordedV1>());
        var completed = Assert.Single(outbox.Messages.OfType<AgentStepCompletedV1>());
        Assert.Equal(0.006m, completed.Usage.CostUsd);
        Assert.Equal(AgentRoles.Planner, completed.Role);
    }

    [Fact]
    public async Task Only_the_first_attempt_to_finish_reports_the_step()
    {
        var models = new ScriptedModels();
        models.Answers[Purposes.Plan] = _ => new { subQuestions = new[] { new { subQuestion = "S", queries = new[] { "q" } } }, reuse = Array.Empty<string>() };
        var ledger = new InMemoryStepBudgetLedger();
        var step = Guid.NewGuid();
        var first = new RecordingOutbox();
        var second = new RecordingOutbox();

        await new StepExecutor(new StepScope(ledger), new UsageCollector(), first, new FixedClock())
            .ExecuteAsync(new ExecutePlannerV1(_run, step, 2, "Q", 0.03m), new Planner(models, new FakeKnowledge(), _options), false, Ct);
        var late = await new StepExecutor(new StepScope(ledger), new UsageCollector(), second, new FixedClock())
            .ExecuteAsync(new ExecutePlannerV1(_run, step, 1, "Q", 0.03m), new Planner(models, new FakeKnowledge(), _options), false, Ct);

        Assert.Single(first.Messages.OfType<AgentStepCompletedV1>());
        Assert.True(late.IsSuccess);
        Assert.Empty(second.Messages);
    }

    [Fact]
    public async Task A_step_of_a_finished_run_does_nothing()
    {
        var ledger = new InMemoryStepBudgetLedger();
        await ledger.MarkRunFinishedAsync(_run, DateTimeOffset.UtcNow, Ct);
        var outbox = new RecordingOutbox();

        var result = await new StepExecutor(new StepScope(ledger), new UsageCollector(), outbox, new FixedClock())
            .ExecuteAsync(new ExecutePlannerV1(_run, Guid.NewGuid(), 1, "Q", 0.03m), new Planner(new ScriptedModels(), new FakeKnowledge(), _options), false, Ct);

        Assert.True(result.IsSuccess);
        Assert.Empty(outbox.Messages);
    }
}
