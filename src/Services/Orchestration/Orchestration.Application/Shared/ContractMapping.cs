using System.Text.Json;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Contracts.Runs;
using ResearchAgent.Contracts.Shared;
using ResearchAgent.Contracts.Steps;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Shared;

/// <summary>Explicit mapping between domain types and integration contracts.</summary>
public static class ContractMapping
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static FindingV1 ToContract(this Finding f) => new(
        f.Id, f.Claim, f.Quote, f.SnapshotId, f.StartOffset, f.EndOffset, f.Url, f.Title, f.RetrievedAt, f.ContentHash,
        f.ExtractedByProvider);

    public static Finding ToDomain(this FindingV1 f, Guid? stepId) => new(
        f.FindingId, stepId, f.Claim, f.Quote, f.SnapshotId, f.StartOffset, f.EndOffset, f.Url, f.Title, f.RetrievedAt,
        f.ContentHash, f.ExtractedByProvider);

    public static Support ToSupport(string verdict) => verdict switch
    {
        SupportVerdicts.Supported => Support.Supported,
        SupportVerdicts.Partial => Support.Partial,
        _ => Support.Unsupported,
    };

    public static string ToContract(this StepRole role) => role switch
    {
        StepRole.Planner => AgentRoles.Planner,
        StepRole.SubResearcher => AgentRoles.SubResearcher,
        StepRole.Verifier => AgentRoles.Verifier,
        StepRole.Synthesizer => AgentRoles.Synthesizer,
        _ => AgentRoles.ReportChecker,
    };

    public static string ToContract(this RunStatus status) => status switch
    {
        RunStatus.BudgetExhausted => "budget_exhausted",
        _ => status.ToString().ToLowerInvariant(),
    };

    public static string Serialize(ReportV1 report) => JsonSerializer.Serialize(report, Json);

    public static ReportV1 DeserializeReport(string json) =>
        JsonSerializer.Deserialize<ReportV1>(json, Json) ?? throw new JsonException("Stored report is empty.");

    /// <summary>The command that makes an agent worker perform the step.</summary>
    public static IIntegrationMessage CommandFor(ResearchRun run, RunStep step)
    {
        var cap = step.Reserved.Usd;
        return step.Role switch
        {
            StepRole.Planner => new ExecutePlannerV1(run.Id, step.Id, step.Attempt, run.Question, cap),
            StepRole.SubResearcher => new ExecuteSubResearcherV1(run.Id, step.Id, step.Attempt, run.Question,
                step.SubQuestion ?? run.Question, step.Queries, cap),
            StepRole.Verifier => new ExecuteVerifierV1(run.Id, step.Id, step.Attempt,
                run.Findings.Select(f => f.ToContract()).ToList(), cap),
            StepRole.Synthesizer => new ExecuteSynthesizerV1(run.Id, step.Id, step.Attempt, run.Question,
                run.CitableFindings.Select(f => f.ToContract()).ToList(), cap),
            _ => new ExecuteReportCheckV1(run.Id, step.Id, step.Attempt,
                DeserializeReport(run.ReportJson ?? throw new InvalidOperationException("No report to check.")),
                run.CitableFindings.Select(f => f.ToContract()).ToList(), cap),
        };
    }

    public static ResearchRunCompletedV1 CompletedEvent(ResearchRun run, DateTimeOffset now) => new(
        run.Id,
        run.Question,
        run.Status.ToContract(),
        run.ReportJson is null ? null : DeserializeReport(run.ReportJson),
        run.CitableFindings.Select(f => f.ToContract()).ToList(),
        run.Charged.Usd,
        run.CompletedAt ?? now,
        run.FailureCode);

    public static Money Cost(UsageV1 usage) => Money.FromUsd(usage.CostUsd);
}
