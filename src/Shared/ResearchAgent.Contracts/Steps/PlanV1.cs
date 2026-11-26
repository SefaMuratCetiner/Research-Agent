using ResearchAgent.Contracts.Runs;

namespace ResearchAgent.Contracts.Steps;

public sealed record PlanV1(IReadOnlyList<PlannedSubQuestionV1> SubQuestions, IReadOnlyList<FindingV1> ReusedFindings);
