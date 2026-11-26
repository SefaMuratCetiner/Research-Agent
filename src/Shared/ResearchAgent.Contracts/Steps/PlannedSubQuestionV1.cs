namespace ResearchAgent.Contracts.Steps;

public sealed record PlannedSubQuestionV1(string SubQuestion, IReadOnlyList<string> Queries);
