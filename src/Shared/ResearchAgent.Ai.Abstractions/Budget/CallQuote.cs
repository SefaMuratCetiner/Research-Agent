using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Abstractions.Budget;

/// <summary>The provider and model a call is routed to, and its worst-case cost.</summary>
public sealed record CallQuote(string Provider, string Model, Money WorstCase);
