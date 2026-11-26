using ResearchAgent.Contracts.Runs;

namespace ResearchAgent.Contracts.Steps;

/// <summary>Exactly one member is set, matching the role.</summary>
public sealed record StepOutputV1(
    PlanV1? Plan = null,
    IReadOnlyList<FindingV1>? Findings = null,
    IReadOnlyList<VerificationV1>? Verifications = null,
    ReportV1? Report = null);
