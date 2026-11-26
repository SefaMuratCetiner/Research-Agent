
namespace Knowledge.Application.Shared;

public sealed record ReportSummary(Guid RunId, string Question, string Status, string Title, decimal SpentUsd, DateTimeOffset CompletedAt);
