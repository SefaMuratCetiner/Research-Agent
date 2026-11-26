namespace ResearchAgent.Contracts.Steps;

public sealed record VerificationV1(Guid FindingId, bool QuoteMatched, string Support, string JudgeProvider);
