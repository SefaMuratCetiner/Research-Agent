using Knowledge.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Knowledge.Application.ListReports;

public sealed record ListReportsQuery(int Limit) : IQuery<IReadOnlyList<ReportSummary>>;
