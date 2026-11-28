using Orchestration.Application.Common;
using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.GetRunStatus;

public sealed record GetRunStatusQuery(Guid RunId) : IQuery<RunStatusView>;
