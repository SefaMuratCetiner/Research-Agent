namespace ResearchAgent.Contracts;

/// <summary>Marker for messages that cross a service boundary. The routing key is the type name.</summary>
public interface IIntegrationMessage;

/// <summary>Role names used in step commands and results.</summary>
public static class AgentRoles
{
    public const string Planner = "planner";
    public const string SubResearcher = "sub_researcher";
    public const string Verifier = "verifier";
    public const string Synthesizer = "synthesizer";
    public const string ReportChecker = "report_checker";
}

/// <summary>Support verdicts from the judge model.</summary>
public static class SupportVerdicts
{
    public const string Supported = "supported";
    public const string Partial = "partial";
    public const string Unsupported = "unsupported";
}

// ---------- Commands: Orchestration -> Agent Execution ----------

public sealed record ExecutePlannerV1(
    Guid RunId, Guid StepId, int Attempt, string Question, decimal BudgetCapUsd) : IIntegrationMessage;

public sealed record ExecuteSubResearcherV1(
    Guid RunId, Guid StepId, int Attempt, string Question, string SubQuestion,
    IReadOnlyList<string> Queries, decimal BudgetCapUsd) : IIntegrationMessage;

public sealed record ExecuteVerifierV1(
    Guid RunId, Guid StepId, int Attempt, IReadOnlyList<FindingV1> Findings, decimal BudgetCapUsd) : IIntegrationMessage;

public sealed record ExecuteSynthesizerV1(
    Guid RunId, Guid StepId, int Attempt, string Question, IReadOnlyList<FindingV1> VerifiedFindings,
    decimal BudgetCapUsd) : IIntegrationMessage;

public sealed record ExecuteReportCheckV1(
    Guid RunId, Guid StepId, int Attempt, ReportV1 Report, IReadOnlyList<FindingV1> Findings,
    decimal BudgetCapUsd) : IIntegrationMessage;

// ---------- Results: Agent Execution -> Orchestration ----------

public sealed record AgentStepCompletedV1(
    Guid RunId, Guid StepId, int Attempt, string Role, StepOutputV1 Output, UsageV1 Usage) : IIntegrationMessage;

public sealed record AgentStepFailedV1(
    Guid RunId, Guid StepId, int Attempt, string Role, string ErrorCode, string Reason, UsageV1 Usage) : IIntegrationMessage;

/// <summary>Exactly one member is set, matching the role.</summary>
public sealed record StepOutputV1(
    PlanV1? Plan = null,
    IReadOnlyList<FindingV1>? Findings = null,
    IReadOnlyList<VerificationV1>? Verifications = null,
    ReportV1? Report = null);

public sealed record PlanV1(IReadOnlyList<PlannedSubQuestionV1> SubQuestions, IReadOnlyList<FindingV1> ReusedFindings);

public sealed record PlannedSubQuestionV1(string SubQuestion, IReadOnlyList<string> Queries);

/// <summary>A claim with an exact quote located in a stored snapshot.</summary>
public sealed record FindingV1(
    Guid FindingId,
    string Claim,
    string Quote,
    Guid SnapshotId,
    int StartOffset,
    int EndOffset,
    string Url,
    string Title,
    DateTimeOffset RetrievedAt,
    string ContentHash,
    string ExtractedByProvider);

public sealed record VerificationV1(Guid FindingId, bool QuoteMatched, string Support, string JudgeProvider);

public sealed record ReportV1(
    string Title,
    string Summary,
    IReadOnlyList<ReportSectionV1> Sections,
    IReadOnlyList<CitationV1> Citations);

public sealed record ReportSectionV1(string Heading, IReadOnlyList<ReportSentenceV1> Sentences);

/// <summary><paramref name="CheckStatus"/> is null before the report check, then a value from <see cref="SentenceChecks"/>.</summary>
public sealed record ReportSentenceV1(string Text, IReadOnlyList<Guid> FindingIds, string? CheckStatus = null);

public static class SentenceChecks
{
    public const string Supported = "supported";
    public const string NotFactual = "not_factual";
}

public sealed record CitationV1(
    Guid FindingId, string Url, string Title, DateTimeOffset RetrievedAt, string ContentHash, string Quote,
    Guid SnapshotId, int StartOffset, int EndOffset);

public sealed record UsageV1(decimal CostUsd, long InputTokens, long OutputTokens, int Searches)
{
    public static UsageV1 None { get; } = new(0m, 0, 0, 0);
}

// ---------- Events ----------

public sealed record ResearchRunStartedV1(Guid RunId, string Question, decimal BudgetUsd, DateTimeOffset StartedAt)
    : IIntegrationMessage;

public sealed record ResearchRunCompletedV1(
    Guid RunId,
    string Question,
    string Status,
    ReportV1? Report,
    IReadOnlyList<FindingV1> VerifiedFindings,
    decimal SpentUsd,
    DateTimeOffset CompletedAt,
    string? FailureCode) : IIntegrationMessage;

public sealed record SourcesCapturedV1(
    Guid SnapshotId, string Url, string Title, string ContentHash, DateTimeOffset RetrievedAt, Guid? RunId)
    : IIntegrationMessage;

public sealed record TokenUsageRecordedV1(
    Guid? RunId,
    Guid? StepId,
    string Service,
    string Purpose,
    string Provider,
    string Model,
    long InputTokens,
    long OutputTokens,
    int Searches,
    decimal CostUsd,
    bool CacheHit,
    DateTimeOffset OccurredAt) : IIntegrationMessage;
