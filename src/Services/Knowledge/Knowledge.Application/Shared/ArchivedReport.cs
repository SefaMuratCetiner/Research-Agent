using ResearchAgent.Contracts.Runs;

namespace Knowledge.Application.Shared;

public sealed record ArchivedReport(Guid RunId, string Question, string Status, string Title, string Summary, ReportV1 Report,
    decimal SpentUsd, DateTimeOffset CompletedAt);
