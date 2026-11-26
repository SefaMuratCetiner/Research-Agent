using Orchestration.Application.Shared;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.GetReport;

public sealed record GetReportQuery(Guid RunId) : IQuery<RunReportView>;
