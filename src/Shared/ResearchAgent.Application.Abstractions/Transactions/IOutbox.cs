using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Application.Abstractions.Transactions;

/// <summary>Queues integration messages for the relay to publish after commit.</summary>
public interface IOutbox
{
    void Enqueue(IIntegrationMessage message, Guid? correlationId = null);
}
