using ResearchAgent.Application.Abstractions.Transactions;
using ResearchAgent.Contracts.Common;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

public sealed class RecordingOutbox : IOutbox
{
    public List<IIntegrationMessage> Messages { get; } = [];

    public void Enqueue(IIntegrationMessage message, Guid? correlationId = null) => Messages.Add(message);
}
