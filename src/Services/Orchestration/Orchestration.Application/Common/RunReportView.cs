namespace Orchestration.Application.Common;

public sealed record RunReportView(Guid RunId, string Status, string ReportJson);
