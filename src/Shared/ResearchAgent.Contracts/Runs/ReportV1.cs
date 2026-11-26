namespace ResearchAgent.Contracts.Runs;

public sealed record ReportV1(
    string Title,
    string Summary,
    IReadOnlyList<ReportSectionV1> Sections,
    IReadOnlyList<CitationV1> Citations);
