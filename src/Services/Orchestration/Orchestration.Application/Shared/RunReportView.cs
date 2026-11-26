namespace Orchestration.Application.Shared;

public sealed record RunReportView(Guid RunId, string Status, string ReportJson);
