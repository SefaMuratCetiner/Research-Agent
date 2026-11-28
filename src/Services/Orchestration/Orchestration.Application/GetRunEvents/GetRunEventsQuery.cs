using ResearchAgent.Application.Abstractions.Mediator;

namespace Orchestration.Application.GetRunEvents;

/// <summary>
/// Progress events after a sequence number, for SSE resume with Last-Event-ID. With <see cref="WaitUpTo"/>, an empty
/// page of an unfinished run waits for the next event (or the timeout) before it answers.
/// </summary>
public sealed record GetRunEventsQuery(Guid RunId, long AfterSequence, int Limit = 100, TimeSpan? WaitUpTo = null) : IQuery<RunEventsPage>;
