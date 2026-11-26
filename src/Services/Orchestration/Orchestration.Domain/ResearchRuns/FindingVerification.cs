namespace Orchestration.Domain.ResearchRuns;

public sealed record FindingVerification(bool QuoteMatched, Support Support, string JudgeProvider);
