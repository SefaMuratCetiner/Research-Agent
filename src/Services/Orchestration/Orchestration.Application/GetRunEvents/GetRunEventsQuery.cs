using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.GetRunEvents;

/// <summary>Progress events after a sequence number, for SSE resume with Last-Event-ID.</summary>
public sealed record GetRunEventsQuery(Guid RunId, long AfterSequence, int Limit = 100) : IQuery<RunEventsPage>;
