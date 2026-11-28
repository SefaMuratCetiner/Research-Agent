namespace ResearchAgent.Application.Abstractions.DeadLetters;

/// <summary>The answer of a service's <c>POST /admin/dead-letters/replay</c>.</summary>
public sealed record DeadLetterReplayResult(string Service, int Replayed);
