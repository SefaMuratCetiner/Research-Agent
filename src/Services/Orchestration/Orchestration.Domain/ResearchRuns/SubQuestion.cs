namespace Orchestration.Domain.ResearchRuns;

public sealed record SubQuestion(string Text, IReadOnlyList<string> Queries);
