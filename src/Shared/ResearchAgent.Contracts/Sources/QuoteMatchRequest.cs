namespace ResearchAgent.Contracts.Sources;

public sealed record QuoteMatchRequest(string Quote, int StartOffset, int EndOffset);
