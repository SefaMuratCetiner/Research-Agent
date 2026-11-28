using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Common;

namespace AgentExecution.Tests.Fakes;

internal sealed class RecordingOutbox : IOutbox
{
    public List<IIntegrationMessage> Messages { get; } = [];
    public void Enqueue(IIntegrationMessage message, Guid? correlationId = null) => Messages.Add(message);
}
