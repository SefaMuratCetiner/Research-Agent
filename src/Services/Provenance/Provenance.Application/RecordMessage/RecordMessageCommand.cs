using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Contracts.Shared;

namespace Provenance.Application.RecordMessage;

/// <summary>Record one integration message in the ledger, keyed by its message id.</summary>
public sealed record RecordMessageCommand(Guid MessageId, Guid? CorrelationId, IIntegrationMessage Message) : ICommand;
