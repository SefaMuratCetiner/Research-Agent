using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Contracts.Operations;

/// <summary>Event: an operator moved dead letters of a service back to its queue. Provenance audits it.</summary>
public sealed record DeadLettersReplayedV1(string Service, int Replayed, string Actor, DateTimeOffset ReplayedAt) : IIntegrationMessage;
