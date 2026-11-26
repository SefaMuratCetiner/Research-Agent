namespace ResearchAgent.Contracts.Runs;

/// <summary><paramref name="CheckStatus"/> is null before the report check, then a value from <see cref="Steps.SentenceChecks"/>.</summary>
public sealed record ReportSentenceV1(string Text, IReadOnlyList<Guid> FindingIds, string? CheckStatus = null);
