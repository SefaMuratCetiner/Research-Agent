using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Shared;

namespace Provenance.Application.RecordMessage;

/// <summary>Record one integration message in the ledger, keyed by its message id, with who caused it and its trace.</summary>
public sealed record RecordMessageCommand(
    Guid MessageId, Guid? CorrelationId, IIntegrationMessage Message, string? TraceId = null, string? Actor = null) : ICommand;
