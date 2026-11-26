namespace ResearchAgent.Contracts.Sources;

public sealed record QuoteMatchResponse(bool Matched, int StartOffset, int EndOffset);
