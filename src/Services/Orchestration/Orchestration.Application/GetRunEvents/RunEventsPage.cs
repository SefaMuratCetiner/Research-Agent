using Orchestration.Application.Common;

namespace Orchestration.Application.GetRunEvents;

public sealed record RunEventsPage(IReadOnlyList<RunEventView> Events, bool RunFinished);
