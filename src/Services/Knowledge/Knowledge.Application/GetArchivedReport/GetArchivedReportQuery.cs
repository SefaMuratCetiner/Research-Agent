using Knowledge.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Knowledge.Application.GetArchivedReport;

public sealed record GetArchivedReportQuery(Guid RunId) : IQuery<ArchivedReport>;
