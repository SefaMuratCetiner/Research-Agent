using ResearchAgent.Application.Abstractions.Mediator;

namespace ResearchAgent.Application.Abstractions.DeadLetters;

/// <summary>Moves this service's dead letters back to its queue; <see cref="MaxMessages"/> defaults to 100 and is capped at 1000.</summary>
public sealed record ReplayDeadLettersCommand(int? MaxMessages) : ICommand<DeadLetterReplayResult>;
