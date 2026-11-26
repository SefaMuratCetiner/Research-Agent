namespace ResearchAgent.Contracts.Runs;

public sealed record ReportSectionV1(string Heading, IReadOnlyList<ReportSentenceV1> Sentences);
