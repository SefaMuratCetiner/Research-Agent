using Orchestration.Application.Shared;

namespace Orchestration.Application.GetRunEvents;

public sealed record RunEventsPage(IReadOnlyList<RunEventView> Events, bool RunFinished);
